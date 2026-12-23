// The slice of Unity that Assets/Scripts/UI uses, enough to run and draw it.
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEngine.UI;

namespace UnityEngine
{
    public struct Vector2
    {
        public float x, y; public Vector2(float x, float y) { this.x = x; this.y = y; }
        public static Vector2 zero => new Vector2(0, 0); public static Vector2 one => new Vector2(1, 1);
        public static Vector2 up => new Vector2(0, 1); public static Vector2 down => new Vector2(0, -1);
        public static Vector2 left => new Vector2(-1, 0); public static Vector2 right => new Vector2(1, 0);
        public static Vector2 operator +(Vector2 a, Vector2 b) => new Vector2(a.x + b.x, a.y + b.y);
        public static Vector2 operator -(Vector2 a, Vector2 b) => new Vector2(a.x - b.x, a.y - b.y);
        public static Vector2 operator *(Vector2 a, float k) => new Vector2(a.x * k, a.y * k);
        public static implicit operator Vector2(Vector3 v) => new Vector2(v.x, v.y);
        public static Vector2 LerpUnclamped(Vector2 a, Vector2 b, float k) => a + (b - a) * k;
    }
    public struct Vector3 { public float x, y, z; public Vector3(float x, float y, float z) { this.x = x; this.y = y; this.z = z; } public static Vector3 Lerp(Vector3 a, Vector3 b, float k) => new Vector3(a.x + (b.x - a.x) * k, a.y + (b.y - a.y) * k, a.z + (b.z - a.z) * k); }
    public struct Vector4 { public static Vector4 Lerp(Vector4 a, Vector4 b, float k) => a; }
    public struct Quaternion { public float deg; public static Quaternion Euler(float x, float y, float z) => new Quaternion { deg = z }; }
    public struct Rect { public float x, y, width, height; public Rect(float x, float y, float w, float h) { this.x = x; this.y = y; width = w; height = h; } public float xMin => x; public float yMin => y; public float xMax => x + width; public float yMax => y + height; }
    public struct Color
    {
        public float r, g, b, a; public Color(float r, float g, float b, float a = 1) { this.r = r; this.g = g; this.b = b; this.a = a; }
        public static Color white => new Color(1, 1, 1);
        public static Color Lerp(Color p, Color q, float k) => new Color(p.r + (q.r - p.r) * k, p.g + (q.g - p.g) * k, p.b + (q.b - p.b) * k, p.a + (q.a - p.a) * k);
    }
    public static class Mathf
    {
        public const float PI = MathF.PI;
        public static int Min(int a, int b) => Math.Min(a, b); public static int Max(int a, int b) => Math.Max(a, b);
        public static float Min(float a, float b) => Math.Min(a, b); public static float Max(params float[] v) => v.Max();
        public static int Clamp(int v, int a, int b) => Math.Clamp(v, a, b); public static float Clamp(float v, float a, float b) => Math.Clamp(v, a, b);
        public static float Clamp01(float v) => Math.Clamp(v, 0, 1); public static float Abs(float v) => Math.Abs(v);
        public static float Sin(float v) => MathF.Sin(v); public static float Cos(float v) => MathF.Cos(v); public static float Sqrt(float v) => MathF.Sqrt(v); public static float Exp(float v) => MathF.Exp(v); public static float Pow(float a, float b) => MathF.Pow(a, b);
        public static int RoundToInt(float v) => (int)Math.Round(v); public static int CeilToInt(float v) => (int)MathF.Ceiling(v);
        public static float MoveTowards(float a, float b, float d) => Math.Abs(b - a) <= d ? b : a + Math.Sign(b - a) * d;
    }
    public static class Random { public static System.Random Rng = new System.Random(1); public static int Range(int a, int b) => Rng.Next(a, b); }
    public static class Time { public static float deltaTime = 1 / 30f, realtimeSinceStartup; }
    public static class Debug { public static void Log(object o) { } public static void LogWarning(object o) { } public static void LogError(object o) => throw new Exception(o.ToString()); }
    [AttributeUsage(AttributeTargets.All)] public class SerializeField : Attribute { }
    [AttributeUsage(AttributeTargets.All)] public class HeaderAttribute : Attribute { public HeaderAttribute(string s) { } }
    [AttributeUsage(AttributeTargets.All)] public class TooltipAttribute : Attribute { public TooltipAttribute(string s) { } }
    [AttributeUsage(AttributeTargets.All)] public class RequireComponent : Attribute { public RequireComponent(Type t) { } }
    public enum RuntimeInitializeLoadType { AfterSceneLoad }
    public class RuntimeInitializeOnLoadMethodAttribute : Attribute { public RuntimeInitializeOnLoadMethodAttribute(RuntimeInitializeLoadType t) { } }

    public class Object
    {
        public bool dead;
        public static bool operator ==(Object a, Object b) => ReferenceEquals(a, b) || (a is null ? b.dead : b is null && a.dead);
        public static bool operator !=(Object a, Object b) => !(a == b);
        public static void Destroy(Object o) => World.Doomed.Add(o);
        public static void DontDestroyOnLoad(Object o) { }
    }
    public class Component : Object
    {
        public GameObject gameObject; public Transform transform => gameObject.transform;
        public T GetComponent<T>() where T : class => gameObject.GetComponent<T>();
    }
    public class Behaviour : Component { }
    public class MonoBehaviour : Behaviour
    {
        public bool started; public readonly List<Stack<IEnumerator>> routines = new();
        public object StartCoroutine(IEnumerator e) { var s = new Stack<IEnumerator>(); s.Push(e); World.Step(s); routines.Add(s); return s; }
    }
    public class GameObject : Object
    {
        public string name, tag; public Transform transform; public bool activeSelf = true; public readonly List<Component> parts = new();
        public GameObject(string name, params Type[] types)
        {
            this.name = name; transform = types.Contains(typeof(RectTransform)) ? new RectTransform() : new Transform(); transform.gameObject = this; World.Roots.Add(transform);
            parts.Add(transform); foreach (var t in types) if (t != typeof(RectTransform)) Add((Component)Activator.CreateInstance(t));
        }
        private Component Add(Component c) { c.gameObject = this; parts.Add(c); World.Call(c, "Awake"); return c; }
        public T AddComponent<T>() where T : Component => (T)Add(Activator.CreateInstance<T>());
        public T GetComponent<T>() where T : class => parts.OfType<T>().FirstOrDefault();
        public void SetActive(bool on) => activeSelf = on;
    }
    public class Transform : Component
    {
        public Transform parent; public readonly List<Transform> kids = new(); public Vector3 localScale = new Vector3(1, 1, 1); public Quaternion localRotation;
        public int childCount => kids.Count; public Transform GetChild(int i) => kids[i];
        public void SetParent(Transform p, bool keep) { if (parent is null) World.Roots.Remove(this); else parent.kids.Remove(this); parent = p; p.kids.Add(this); }
        public Vector3 TransformPoint(Vector3 p) => p; public Vector3 InverseTransformPoint(Vector3 p) => p; // the preview lays things on the table itself
        public void SetAsLastSibling() { parent.kids.Remove(this); parent.kids.Add(this); }
    }
    public class RectTransform : Transform
    {
        public Vector2 anchorMin = new Vector2(.5f, .5f), anchorMax = new Vector2(.5f, .5f), pivot = new Vector2(.5f, .5f), sizeDelta, anchoredPosition;
        public Vector2 Size { get { if (parent is not RectTransform p) return World.Screen; var s = p.Size; return new Vector2((anchorMax.x - anchorMin.x) * s.x + sizeDelta.x, (anchorMax.y - anchorMin.y) * s.y + sizeDelta.y); } }
        public Rect rect { get { var s = Size; return new Rect(-s.x / 2, -s.y / 2, s.x, s.y); } }
    }
    public class Sprite : Object { public Texture texture; public string name; public float border; }
    public class Font : Object { public string name; }
    public static class Resources
    {
        public static T Load<T>(string path) where T : Object
        {
            if (typeof(T) == typeof(AudioClip)) return File.Exists($"{World.Repo}/Assets/Resources/{path}.wav") || File.Exists($"{World.Repo}/Assets/Resources/{path}.ogg") ? (T)(Object)new AudioClip() : null;
            if (!File.Exists($"{World.Repo}/Assets/Resources/{path}.{(typeof(T) == typeof(Font) ? "ttf" : "png")}")) return null;
            string n = path.Split('/').Last();
            if (typeof(T) == typeof(Font)) return (T)(Object)new Font { name = n };
            return (T)(Object)new Sprite { texture = new Texture(), name = n, border = n == "ui_pill" ? 56 : n == "ui_card" ? 32 : n == "ui_tile" ? 8 : n == "ui_shadow" ? 64 : 0 };
        }
    }
    public class AudioClip : Object { }
    public class AudioSource : Behaviour { public AudioClip clip; public float volume, pitch; public bool loop, isPlaying; public void Play() => isPlaying = true; public void Stop() => isPlaying = false; }
    public class AudioListener : Behaviour { }
    public enum CameraClearFlags { SolidColor }
    public class Camera : Behaviour { public static Camera main; public Camera() { main = this; } public CameraClearFlags clearFlags; public Color backgroundColor; }
    public enum TouchScreenKeyboardType { Default, ASCIICapable }
    public class TouchScreenKeyboard
    {
        public enum Status { Visible, Done } public Status status = Status.Done; public string text; public static string Typed = "منى";
        public static bool visible => false;
        public static TouchScreenKeyboard Open(string t, TouchScreenKeyboardType k, bool a, bool b, bool c, bool d, string e, int n) => new TouchScreenKeyboard { text = Typed };
    }
    public static class PlayerPrefs
    {
        static readonly Dictionary<string, object> Kept = new();
        public static string GetString(string k, string d) => Kept.TryGetValue(k, out var v) ? (string)v : d; public static void SetString(string k, string v) => Kept[k] = v;
        public static int GetInt(string k, int d) => Kept.TryGetValue(k, out var v) ? (int)v : d; public static void SetInt(string k, int v) => Kept[k] = v;
        public static void DeleteKey(string k) => Kept.Remove(k); public static void Save() { }
    }
    public static class GUIUtility { public static string systemCopyBuffer; }
    public class Texture : Object { }
    public static class Application { public static int targetFrameRate; }
    public static class SleepTimeout { public const int NeverSleep = -1; }
    public static class Screen { public static int sleepTimeout; public static int width => (int)World.Screen.x; public static int height => (int)World.Screen.y; public static Rect safeArea => new Rect(width > 2100 ? 90 : 0, 0, width > 2100 ? width - 90 : width, height); /* wide phones have a camera hole at one end */ }
    public enum RenderMode { ScreenSpaceOverlay }
    public class Canvas : Behaviour { public RenderMode renderMode; }
    public class ScrollRect : Behaviour { public RectTransform content, viewport; public bool horizontal; public float scrollSensitivity; }
    public class CanvasGroup : Behaviour { public float alpha = 1; public bool blocksRaycasts = true; }
    public enum TextAnchor { MiddleLeft, MiddleCenter, MiddleRight }
    public enum HorizontalWrapMode { Overflow }
    public enum VerticalWrapMode { Overflow }
    public struct TextGenerationSettings { public float scaleFactor; public Text t; }
    public class TextGenerator
    {
        public float GetPreferredWidth(string s, TextGenerationSettings g)
        {
            var w = World.Advance[g.t.font.name]; float sum = 0;
            foreach (char c in s) { if (!w.TryGetValue(c, out var a)) throw new Exception($"{g.t.font.name} has no glyph for U+{(int)c:X4} in '{s}'"); sum += a; }
            return sum * g.t.fontSize;
        }
    }

    public static class World
    {
        public static string Repo; public static Vector2 Screen = new Vector2(1080, 1920);
        public static readonly List<Transform> Roots = new(); public static readonly List<Object> Doomed = new();
        public static Dictionary<string, Dictionary<char, float>> Advance;
        public static void Call(object o, string m)
        {
            for (var t = o.GetType(); t != null; t = t.BaseType)
            {
                var f = t.GetMethod(m, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.DeclaredOnly, Type.EmptyTypes);
                if (f != null) { try { f.Invoke(o, null); } catch (TargetInvocationException e) { System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(e.InnerException).Throw(); } return; }
            }
        }
        public static bool Step(Stack<IEnumerator> s)
        {
            while (s.Count > 0)
            {
                if (!s.Peek().MoveNext()) { s.Pop(); continue; }
                if (s.Peek().Current is IEnumerator inner) { s.Push(inner); continue; }
                return true;
            }
            return false;
        }
        public static IEnumerable<Transform> Active(IEnumerable<Transform> from)
        {
            foreach (var t in from.ToList()) if (!t.dead && t.gameObject.activeSelf) { yield return t; foreach (var k in Active(t.kids)) yield return k; }
        }
        public static void Frame()
        {
            foreach (var t in Active(Roots).ToList())
                foreach (var m in t.gameObject.parts.OfType<MonoBehaviour>().ToList())
                {
                    if (m.dead) continue;
                    if (!m.started) { m.started = true; Call(m, "Start"); }
                    Call(m, "Update");
                    foreach (var r in m.routines.ToList()) if (!Step(r)) m.routines.Remove(r);
                }
            foreach (var o in Doomed.ToList()) Kill(o is Component c ? c.gameObject : (GameObject)o);
            Doomed.Clear();
        }
        private static void Kill(GameObject g)
        {
            g.dead = true; foreach (var p in g.parts) { p.dead = true; Call(p, "OnDestroy"); } g.transform.parent?.kids.Remove(g.transform); Roots.Remove(g.transform);
            foreach (var k in g.transform.kids.ToList()) Kill(k.gameObject);
        }
    }
}

namespace UnityEngine.Networking
{
    public class DownloadHandler { public string text = ""; } public class DownloadHandlerBuffer : DownloadHandler { } public class UploadHandlerRaw { public UploadHandlerRaw(byte[] b) { } }
    public class UnityWebRequest : IDisposable
    {
        public DownloadHandler downloadHandler; public UploadHandlerRaw uploadHandler; public int timeout; public long responseCode;
        public UnityWebRequest(string url, string method) { } public void SetRequestHeader(string k, string v) { } public object SendWebRequest() => null; public void Dispose() { }
    }
}

namespace UnityEngine.EventSystems
{
    public class PointerEventData { }
    public interface IPointerDownHandler { void OnPointerDown(PointerEventData e); }
    public interface IPointerUpHandler { void OnPointerUp(PointerEventData e); }
    public class EventSystem : Behaviour { }
    public class StandaloneInputModule : Behaviour { }
}

namespace UnityEngine.UI
{
    public class Graphic : MonoBehaviour { public Color color = Color.white; public bool raycastTarget = true; public RectTransform rectTransform => (RectTransform)transform; }
    public struct UIVertex { public Vector3 position; public Vector4 uv0; }
    public class BaseMeshEffect : MonoBehaviour { public bool IsActive() => true; public virtual void ModifyMesh(VertexHelper vh) { } }
    public class Shadow : BaseMeshEffect { public Color effectColor; public Vector2 effectDistance; }
    public class VertexHelper
    {
        public readonly List<(Vector3 p, float a, Vector2 uv)> verts = new(); public readonly List<int> tris = new();
        public int currentVertCount => verts.Count; public void PopulateUIVertex(ref UIVertex v, int i) => v.position = verts[i].p; public void SetUIVertex(UIVertex v, int i) => verts[i] = (v.position, verts[i].a, verts[i].uv);
        public void Clear() { verts.Clear(); tris.Clear(); } public void AddVert(Vector3 p, Color c, Vector2 uv) => verts.Add((p, c.a, uv)); public void AddVert(UIVertex v) => verts.Add((v.position, 1, default)); public void AddTriangle(int a, int b, int c) { tris.Add(a); tris.Add(b); tris.Add(c); }
    }
    public class MaskableGraphic : Graphic { public virtual Texture mainTexture => null; public void SetVerticesDirty() { } public void SetMaterialDirty() { } protected virtual void OnPopulateMesh(VertexHelper vh) { } }
    public class Image : Graphic { public enum Type { Simple, Sliced } public Sprite sprite; public Type type; public float pixelsPerUnitMultiplier = 1; public bool preserveAspect; }
    public class Text : Graphic
    {
        public Font font; public int fontSize; public TextAnchor alignment; public float lineSpacing = 1; public string text = ""; public HorizontalWrapMode horizontalOverflow; public VerticalWrapMode verticalOverflow;
        public TextGenerator cachedTextGenerator = new TextGenerator(); public TextGenerationSettings GetGenerationSettings(Vector2 v) => new TextGenerationSettings { t = this };
    }
    public class Selectable : Behaviour { public enum Transition { None } public Transition transition; public Graphic targetGraphic; }
    public class Button : Selectable { public class Click { public Action go; public void AddListener(Action a) => go += a; } public Click onClick = new Click(); }
    public class RectMask2D : Behaviour { }
    public class GraphicRaycaster : Behaviour { }
    public class CanvasScaler : Behaviour { public enum ScaleMode { ScaleWithScreenSize } public enum ScreenMatchMode { Expand } public ScaleMode uiScaleMode; public ScreenMatchMode screenMatchMode; public Vector2 referenceResolution; }
}
