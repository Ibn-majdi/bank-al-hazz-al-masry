using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;

namespace BankAlHazz.UI
{
    /// <summary>
    /// Which Unity Cloud project the rooms live in. The project id is not a
    /// secret: it is inside every game that uses these services.
    /// </summary>
    public static class OnlineConfig
    {
        public const string ProjectId = "dc13dd57-7010-4eb2-95e6-e93c5c5dbdb1"; // from cloud.unity.com: project settings, Project ID
        public static bool Ready => ProjectId.Length > 0;
    }

    /// <summary>
    /// Unity's Authentication, Lobby and Cloud Code services over plain HTTPS. No
    /// account is asked for: each phone gets an anonymous player.
    /// </summary>
    public class UnityLobby : ILobbyService
    {
        private const string Auth = "https://player-auth.services.api.unity.com/v1/authentication/", Rooms = "https://lobby.services.api.unity.com/v1/",
            Server = "https://cloud-code.services.api.unity.com/v1/projects/" + OnlineConfig.ProjectId + "/modules/BankTable/";
        private const string SessionKey = "session";

        private readonly MonoBehaviour runner;
        private string token;
        private float tokenUntil;

        public UnityLobby(MonoBehaviour owner) { runner = owner; }

        public string MyId { get; private set; }

        public void Create(int maxPlayers, Dictionary<string, string> data, Dictionary<string, string> mine, Action<LobbyReply> done) =>
            Send("POST", "create", () => new Dictionary<string, object>
            {
                { "name", "room" }, { "maxPlayers", maxPlayers }, { "isPrivate", true }, { "player", Me(mine) }, { "data", Pack(data) }
            }, done);

        public void Join(string code, Dictionary<string, string> mine, Action<LobbyReply> done) =>
            Send("POST", "joinbycode", () => new Dictionary<string, object> { { "lobbyCode", code }, { "player", Me(mine) } }, reply =>
            {
                if (reply.Error == "e_already") runner.StartCoroutine(FindMine(code, reply, done)); else done(reply);
            });

        /// <summary>The reply to an earlier try was lost, so this phone is inside without knowing the room's id.</summary>
        private IEnumerator FindMine(string code, LobbyReply otherwise, Action<LobbyReply> done)
        {
            List<object> ids;
            using (var request = Request("GET", Rooms + "joined", null))
            {
                request.SetRequestHeader("Authorization", "Bearer " + token);
                yield return request.SendWebRequest();
                ids = MiniJson.Parse(request.downloadHandler.text) as List<object>;
            }
            LobbyReply found = null;
            for (int i = 0; ids != null && i < ids.Count && found == null; i++)
                yield return Run("GET", ids[i] as string, null, r => { if (r.Lobby != null && r.Lobby.Code == code) found = r; }, 0);
            done(found ?? otherwise);
        }

        public void Get(string lobbyId, int known, Action<LobbyReply> done) => Send("GET", lobbyId, null, done, known);

        public void Update(string lobbyId, Dictionary<string, string> data, Action<LobbyReply> done) =>
            Send("POST", lobbyId, () => new Dictionary<string, object> { { "data", Pack(data) } }, done);

        public void UpdateMe(string lobbyId, Dictionary<string, string> mine, Action<LobbyReply> done) =>
            Send("POST", lobbyId + "/players/" + MyId, () => new Dictionary<string, object> { { "data", Pack(mine) } }, done);

        public void KeepAlive(string lobbyId) => Send("POST", lobbyId + "/heartbeat", () => new Dictionary<string, object>(), r => { });

        public void Leave(string lobbyId) => Send("DELETE", lobbyId + "/players/" + MyId, null, r => { });

        public void OpenTable(string lobbyId, Action<TableReply> done) =>
            runner.StartCoroutine(Ask("Open", new Dictionary<string, object> { { "room", lobbyId } }, done));

        public void PlayTable(string lobbyId, int match, int step, string choice, Action<TableReply> done) =>
            runner.StartCoroutine(Ask("Play", new Dictionary<string, object> { { "room", lobbyId }, { "match", match }, { "step", step }, { "choice", choice } }, done));

        /// <summary>A function of the game server (Server/Module.cs).</summary>
        private IEnumerator Ask(string function, Dictionary<string, object> values, Action<TableReply> done)
        {
            if (token == null || Time.realtimeSinceStartup > tokenUntil) yield return SignIn();
            if (token == null) { done(new TableReply { Error = "e_network" }); yield break; }
            using (var request = Request("POST", Server + function, MiniJson.Write(new Dictionary<string, object> { { "params", values } })))
            {
                request.timeout = 16; // the server may have to wake up; it gives up after 15 seconds itself
                request.SetRequestHeader("Authorization", "Bearer " + token);
                yield return request.SendWebRequest();
                if (request.responseCode == 401) token = null;
                done(TableReply.Read(request.responseCode, MiniJson.Parse(request.downloadHandler.text)));
            }
        }

        private Dictionary<string, object> Me(Dictionary<string, string> data) => new Dictionary<string, object> { { "id", MyId }, { "data", Pack(data) } };

        private static Dictionary<string, object> Pack(Dictionary<string, string> data)
        {
            var packed = new Dictionary<string, object>();
            foreach (var pair in data) packed[pair.Key] = new Dictionary<string, object> { { "value", pair.Value }, { "visibility", "member" } };
            return packed;
        }

        private static Dictionary<string, string> Unpack(object data)
        {
            var plain = new Dictionary<string, string>();
            var d = data as Dictionary<string, object>;
            if (d != null) foreach (var pair in d) plain[pair.Key] = MiniJson.At(pair.Value, "value") as string ?? "";
            return plain;
        }

        /// <summary>Null when the reply does not describe a room.</summary>
        public static LobbyState Read(object json)
        {
            var state = new LobbyState { Id = MiniJson.At(json, "id") as string, Code = MiniJson.At(json, "lobbyCode") as string ?? "", HostId = MiniJson.At(json, "hostId") as string, Data = Unpack(MiniJson.At(json, "data")) };
            var players = MiniJson.At(json, "players") as List<object>;
            if (state.Id == null || players == null) return null;
            foreach (object p in players) state.Members.Add(new LobbyMember { Id = MiniJson.At(p, "id") as string, Data = Unpack(MiniJson.At(p, "data")) });
            object version = MiniJson.At(json, "version");
            if (version is double) state.Version = (int)(double)version;
            else int.TryParse(version as string, out state.Version);
            return state;
        }

        // ---- requests ---------------------------------------------------------------

        private void Send(string method, string path, Func<object> body, Action<LobbyReply> done, int known = 0) =>
            runner.StartCoroutine(Run(method, path, body, done, known));

        private IEnumerator Run(string method, string path, Func<object> body, Action<LobbyReply> done, int known)
        {
            if (token == null || Time.realtimeSinceStartup > tokenUntil) yield return SignIn();
            if (token == null) { done(new LobbyReply { Error = "e_network" }); yield break; }
            // the path is made before sign-in the first time, when there was no player id yet
            using (var request = Request(method, Rooms + path, body == null ? null : MiniJson.Write(body())))
            {
                request.SetRequestHeader("Authorization", "Bearer " + token);
                if (known > 0) request.SetRequestHeader("If-None-Match", known.ToString()); // 304 when nothing changed
                yield return request.SendWebRequest();
                object json = MiniJson.Parse(request.downloadHandler.text);
                string error = ErrorOf(method, path, request.responseCode, json);
                if (request.responseCode == 401) token = null; // sign in again next time
                done(new LobbyReply { Error = error, Lobby = error == null ? Read(json) : null });
            }
        }

        /// <summary>The statuses are in the service's reference: docs.unity.com/en-us/oas-lobby/1.0.0</summary>
        public static string ErrorOf(string method, string path, long status, object json)
        {
            if (status >= 200 && status < 300 || status == 304) return null;
            if (status == 0 || status >= 500 || status == 401) return "e_network";
            if (status == 429) return "e_busy";
            // a private room is hidden from those outside it; writing it is refused to all but the host
            if (status == 404 || status == 403 && method == "GET") return "e_not_found";
            string words = ((MiniJson.At(json, "title") as string ?? "") + " " + (MiniJson.At(json, "detail") as string ?? "")).ToLowerInvariant();
            if (path == "joinbycode")
            {
                if (words.Contains("already")) return "e_already";
                if (status == 409) return "e_full";
                if (status == 400) return "e_not_found"; // not the shape of a code
            }
            return "e_other";
        }

        private static UnityWebRequest Request(string method, string url, string body)
        {
            var request = new UnityWebRequest(url, method) { downloadHandler = new DownloadHandlerBuffer(), timeout = 10 };
            if (body != null)
            {
                request.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(body));
                request.SetRequestHeader("Content-Type", "application/json");
            }
            return request;
        }

        /// <summary>The same phone stays the same player, so it can return to its room.</summary>
        private IEnumerator SignIn()
        {
            string session = PlayerPrefs.GetString(SessionKey, "");
            for (int attempt = session == "" ? 1 : 0; attempt < 2; attempt++)
            {
                string body = attempt == 0 ? MiniJson.Write(new Dictionary<string, object> { { "sessionToken", session } }) : "{}";
                using (var request = Request("POST", Auth + (attempt == 0 ? "session-token" : "anonymous"), body))
                {
                    request.SetRequestHeader("ProjectId", OnlineConfig.ProjectId);
                    yield return request.SendWebRequest();
                    if (request.responseCode == 0 || request.responseCode == 429 || request.responseCode >= 500) yield break; // not a refusal: keep the saved player
                    object json = MiniJson.Parse(request.downloadHandler.text);
                    token = MiniJson.At(json, "idToken") as string;
                    if (token == null) continue;
                    MyId = MiniJson.At(json, "userId") as string ?? MiniJson.At(json, "user", "id") as string;
                    object seconds = MiniJson.At(json, "expiresIn");
                    double life;
                    if (seconds is double) life = (double)seconds; else if (!double.TryParse(seconds as string, out life)) life = 3600;
                    tokenUntil = Time.realtimeSinceStartup + (float)life * .8f;
                    PlayerPrefs.SetString(SessionKey, MiniJson.At(json, "sessionToken") as string ?? "");
                    PlayerPrefs.Save();
                    yield break;
                }
            }
        }
    }
}
