using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using Newtonsoft.Json;
using Unity.Services.CloudCode.Apis;
using Unity.Services.CloudCode.Apis.Extensions;
using Unity.Services.CloudCode.Core;
using Unity.Services.CloudCode.Shared;
using Unity.Services.CloudSave.Model;
using Unity.Services.Lobby.Model;

namespace BankAlHazz.Server
{
    public class ModuleConfig : ICloudCodeSetup
    {
        public void Setup(ICloudCodeConfig config) => config.AddGameApiClient();
    }

    /// <summary>What phones may call. Who calls comes from Unity's sign-in, never from the request.</summary>
    public class Module
    {
        private readonly IGameApiClient api;
        private readonly ILogger<Module> logger;
        public Module(IGameApiClient a, ILogger<Module> l) { api = a; logger = l; }

        /// <summary>The version of the rules here; phones must have the same.</summary>
        [CloudCodeFunction("Hello")]
        public string Hello() => RoomSession.Protocol;

        [CloudCodeFunction("Open")]
        public Task<TableReply> Open(IExecutionContext context, string room) =>
            new Table(new CloudStore(context, api, logger)).Open(room, context.PlayerId);

        [CloudCodeFunction("Play")]
        public Task<TableReply> Play(IExecutionContext context, string room, int match, int step, string choice) =>
            new Table(new CloudStore(context, api, logger)).Play(room, context.PlayerId, match, step, choice);
    }

    /// <summary>Matches in Cloud Save's private game data, rooms in Lobby.</summary>
    public class CloudStore : ITableStore
    {
        private const string Key = "match";
        private readonly IExecutionContext context;
        private readonly IGameApiClient api;
        private readonly ILogger logger;

        public CloudStore(IExecutionContext c, IGameApiClient a, ILogger l) { context = c; api = a; logger = l; }

        public long Now => DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();

        private static string Id(string room) => "table-" + room;
        private static bool Is(ApiException e, int status) => e.Response != null && (int)e.Response.StatusCode == status;

        public async Task<Sitting> Load(string room)
        {
            try
            {
                var got = await api.CloudSaveData.GetPrivateCustomItemsAsync(context, context.ServiceToken, context.ProjectId, Id(room), new List<string> { Key });
                var item = got.Data.Results.FirstOrDefault();
                if (item == null) return null;
                var sitting = JsonConvert.DeserializeObject<Sitting>(item.Value.ToString());
                sitting.Lock = item.WriteLock;
                return sitting;
            }
            catch (ApiException e) when (Is(e, 404)) { return null; }
        }

        public async Task<bool> Save(string room, Sitting sitting)
        {
            try
            {
                await api.CloudSaveData.SetPrivateCustomItemAsync(context, context.ServiceToken, context.ProjectId, Id(room),
                    new SetItemBody(Key, JsonConvert.SerializeObject(sitting), sitting.Lock));
                return true;
            }
            catch (ApiException e) when (Is(e, 409)) { return false; }
        }

        public async Task<LobbyState> Room(string room)
        {
            try
            {
                var got = (await api.Lobby.GetLobbyAsync(context, context.AccessToken, room)).Data;
                var state = new LobbyState { Id = got.Id, Code = got.LobbyCode, HostId = got.HostId, Version = got.VarVersion };
                foreach (var d in got.Data ?? new Dictionary<string, DataObject>()) state.Data[d.Key] = d.Value.Value ?? "";
                foreach (var p in got.Players) state.Members.Add(new LobbyMember { Id = p.Id, Data = (p.Data ?? new Dictionary<string, PlayerDataObject>()).ToDictionary(d => d.Key, d => d.Value.Value ?? "") });
                return state;
            }
            catch (ApiException e) when (Is(e, 404) || Is(e, 403)) { return null; }
        }

        /// <summary>
        /// Everybody reads the match in the room. The match itself is safe already,
        /// so a failure here only means that the next call shows it.
        /// </summary>
        public async Task Show(string room, string host, Dictionary<string, string> data)
        {
            var request = new UpdateRequest(data: data.ToDictionary(d => d.Key, d => new DataObject(d.Value, DataObject.VisibilityEnum.Member)));
            for (int attempt = 0; attempt < 2; attempt++)
            {
                try
                {
                    await api.Lobby.UpdateLobbyAsync(context, context.ServiceToken, room, impersonatedUserId: host, updateRequest: request);
                    return;
                }
                catch (ApiException e)
                {
                    logger.LogWarning("The room could not be written: {Message}", e.Message);
                    var now = await Room(room); // the host may have left
                    if (now == null || now.HostId == host) return;
                    host = now.HostId;
                }
            }
        }
    }
}
