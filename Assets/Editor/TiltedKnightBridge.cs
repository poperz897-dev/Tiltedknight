using System;
using System.Collections.Concurrent;
using System.IO;
using System.Net;
using System.Text;
using System.Threading;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace TiltedKnight.EditorTools
{
    /// <summary>
    /// Local, read-only inspection bridge for external development tools.
    /// Binds only to loopback and requires a per-project bearer token.
    /// No arbitrary code execution or filesystem access is exposed.
    /// </summary>
    [InitializeOnLoad]
    public static class TiltedKnightBridge
    {
        const int Port = 47831;
        const string TokenFile = "Library/TiltedKnightBridge.token";

        [Serializable] internal sealed class Status
        {
            public string project;
            public string unityVersion;
            public string scene;
            public bool isPlaying;
            public bool isCompiling;
            public string selectedObject;
            public int rootObjectCount;
            public string bridgeVersion;
        }

        [Serializable] internal sealed class Node
        {
            public string name;
            public string type;
            public string position;
            public string active;
            public string[] components;
            public Node[] children;
        }

        [Serializable] internal sealed class Hierarchy
        {
            public string scene;
            public Node[] roots;
        }

        [Serializable] internal sealed class LogEntry
        {
            public string time;
            public string type;
            public string message;
            public string stack;
        }

        [Serializable] internal sealed class LogResult
        {
            public LogEntry[] entries;
        }

        [Serializable] internal sealed class Diagnostics
        {
            public Status status;
            public Hierarchy hierarchy;
            public LogResult console;
        }

        sealed class PendingRequest
        {
            public HttpListenerContext context;
            public ManualResetEventSlim done = new ManualResetEventSlim(false);
            public string body;
        }

        static readonly ConcurrentQueue<PendingRequest> pending = new ConcurrentQueue<PendingRequest>();
        static readonly ConcurrentQueue<LogEntry> logs = new ConcurrentQueue<LogEntry>();
        static HttpListener listener;
        static Thread listenerThread;
        static string token;
        static bool started;

        static TiltedKnightBridge()
        {
            EditorApplication.update += ProcessRequests;
            Application.logMessageReceivedThreaded += CaptureLog;
            EditorApplication.quitting += Stop;
            Start();
        }

        static void Start()
        {
            if (started || Application.isBatchMode) return;
            try
            {
                string projectRoot = Directory.GetParent(Application.dataPath).FullName;
                string tokenPath = Path.Combine(projectRoot, TokenFile);
                Directory.CreateDirectory(Path.GetDirectoryName(tokenPath));
                token = Guid.NewGuid().ToString("N") + Guid.NewGuid().ToString("N");
                File.WriteAllText(tokenPath, token, Encoding.UTF8);

                listener = new HttpListener();
                listener.Prefixes.Add("http://127.0.0.1:" + Port + "/");
                listener.Start();
                started = true;
                listenerThread = new Thread(Listen) { IsBackground = true, Name = "TiltedKnight local bridge" };
                listenerThread.Start();
                Debug.Log("[TiltedKnight Bridge] Read-only local bridge listening on 127.0.0.1:" + Port + ". Token: " + TokenFile);
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[TiltedKnight Bridge] Could not start local bridge: " + ex.Message);
                Stop();
            }
        }

        static void Listen()
        {
            while (listener != null && listener.IsListening)
            {
                try
                {
                    var context = listener.GetContext();
                    var request = new PendingRequest { context = context };
                    if (!Authorized(context.Request))
                    {
                        Write(context.Response, 401, "{\"error\":\"Unauthorized\"}");
                        continue;
                    }
                    pending.Enqueue(request);
                    request.done.Wait(5000);
                    if (!request.done.IsSet)
                        Write(context.Response, 504, "{\"error\":\"Unity Editor did not process the request in time\"}");
                }
                catch (HttpListenerException) { break; }
                catch (ObjectDisposedException) { break; }
                catch (Exception ex) { Debug.LogWarning("[TiltedKnight Bridge] " + ex.Message); }
            }
        }

        static bool Authorized(HttpListenerRequest request)
        {
            string header = request.Headers["Authorization"];
            return !string.IsNullOrEmpty(token) && header == "Bearer " + token;
        }

        static void ProcessRequests()
        {
            while (pending.TryDequeue(out var item))
            {
                try
                {
                    string path = item.context.Request.Url.AbsolutePath.Trim('/').ToLowerInvariant();
                    string body;
                    if (item.context.Request.HttpMethod != "GET")
                        body = "{\"error\":\"Only GET requests are supported\"}";
                    else if (path == "status")
                        body = JsonUtility.ToJson(GetStatus());
                    else if (path == "hierarchy")
                        body = JsonUtility.ToJson(GetHierarchy());
                    else if (path == "console")
                        body = JsonUtility.ToJson(GetLogs());
                    else
                        body = "{\"error\":\"Unknown endpoint. Use /status, /hierarchy, or /console\"}";
                    Write(item.context.Response, path == "status" || path == "hierarchy" || path == "console" ? 200 : 404, body);
                }
                catch (Exception ex)
                {
                    try { Write(item.context.Response, 500, JsonUtility.ToJson(new Error { error = ex.ToString() })); }
                    catch { }
                }
                finally { item.done.Set(); }
            }
        }

        [Serializable] sealed class Error { public string error; }

        internal static Status GetStatus()
        {
            Scene scene = SceneManager.GetActiveScene();
            var roots = scene.IsValid() ? scene.GetRootGameObjects() : Array.Empty<GameObject>();
            return new Status
            {
                project = Application.productName,
                unityVersion = Application.unityVersion,
                scene = scene.path,
                isPlaying = EditorApplication.isPlaying,
                isCompiling = EditorApplication.isCompiling,
                selectedObject = Selection.activeGameObject ? Selection.activeGameObject.name : "",
                rootObjectCount = roots.Length,
                bridgeVersion = "1.0-readonly"
            };
        }

        internal static Hierarchy GetHierarchy()
        {
            Scene scene = SceneManager.GetActiveScene();
            var objects = scene.IsValid() ? scene.GetRootGameObjects() : Array.Empty<GameObject>();
            var roots = new Node[objects.Length];
            for (int i = 0; i < objects.Length; i++) roots[i] = MakeNode(objects[i].transform);
            return new Hierarchy { scene = scene.path, roots = roots };
        }

        const int MaxHierarchyDepth = 5;

        static Node MakeNode(Transform t, int depth = 0)
        {
            var node = new Node
            {
                name = t.name,
                type = "GameObject",
                position = t.position.ToString("F3"),
                active = t.gameObject.activeInHierarchy.ToString()
            };
            var components = t.GetComponents<Component>();
            var componentNames = new string[components.Length];
            for (int i = 0; i < components.Length; i++) componentNames[i] = components[i] ? components[i].GetType().Name : "Missing Script";
            node.components = componentNames;
            // JsonUtility has a hard nesting limit of 10. The full Unity scene tree can be
            // deeper than that, so cap the diagnostic snapshot rather than throwing in OnGUI.
            int childCount = depth >= MaxHierarchyDepth ? 0 : t.childCount;
            node.children = new Node[childCount];
            for (int i = 0; i < childCount; i++) node.children[i] = MakeNode(t.GetChild(i), depth + 1);
            return node;
        }

        internal static LogResult GetLogs()
        {
            var list = logs.ToArray();
            return new LogResult { entries = list };
        }

        static void CaptureLog(string condition, string stackTrace, LogType type)
        {
            logs.Enqueue(new LogEntry
            {
                time = DateTime.Now.ToString("HH:mm:ss.fff"),
                type = type.ToString(),
                message = condition,
                stack = stackTrace
            });
            while (logs.Count > 250) logs.TryDequeue(out _);
        }

        static void Write(HttpListenerResponse response, int status, string body)
        {
            byte[] bytes = Encoding.UTF8.GetBytes(body);
            response.StatusCode = status;
            response.ContentType = "application/json; charset=utf-8";
            response.ContentLength64 = bytes.Length;
            response.Headers["Access-Control-Allow-Origin"] = "http://127.0.0.1";
            try { response.OutputStream.Write(bytes, 0, bytes.Length); }
            finally { response.Close(); }
        }

        static void Stop()
        {
            started = false;
            try { listener?.Stop(); listener?.Close(); } catch { }
            listener = null;
        }
    }

    public sealed class TiltedKnightBridgeWindow : EditorWindow
    {
        [MenuItem("Tilted Knight/Developer Bridge")]
        static void Open() { GetWindow<TiltedKnightBridgeWindow>("TK Bridge"); }

        void OnGUI()
        {
            EditorGUILayout.LabelField("TiltedKnight local inspection bridge", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox("Read-only local API. It exposes the active scene summary, hierarchy and recent Unity Console messages. It cannot execute arbitrary code or edit your project.", MessageType.Info);
            EditorGUILayout.LabelField("Address", "http://127.0.0.1:47831/");
            EditorGUILayout.LabelField("Authentication", "Bearer token in Library/TiltedKnightBridge.token");
            EditorGUILayout.Space();
            if (GUILayout.Button("Reveal token file location"))
                EditorUtility.RevealInFinder(Path.GetFullPath("Library/TiltedKnightBridge.token"));
            if (GUILayout.Button("Copy bridge connection details"))
            {
                string path = Path.GetFullPath("Library/TiltedKnightBridge.token");
                string value = File.Exists(path) ? File.ReadAllText(path).Trim() : "(token not available)";
                EditorGUIUtility.systemCopyBuffer = "Base URL: http://127.0.0.1:47831/\nAuthorization: Bearer " + value + "\nGET /status\nGET /hierarchy\nGET /console";
                ShowNotification(new GUIContent("Connection details copied"));
            }
            EditorGUILayout.Space();
            if (GUILayout.Button("Copy full diagnostics (scene + hierarchy + Console)"))
            {
                var report = new TiltedKnightBridge.Diagnostics { status = TiltedKnightBridge.GetStatus(), hierarchy = TiltedKnightBridge.GetHierarchy(), console = TiltedKnightBridge.GetLogs() };
                EditorGUIUtility.systemCopyBuffer = JsonUtility.ToJson(report, true);
                ShowNotification(new GUIContent("Diagnostics copied to clipboard"));
            }
            if (GUILayout.Button("Refresh this window")) Repaint();
            EditorGUILayout.LabelField("Active scene", UnityEngine.SceneManagement.SceneManager.GetActiveScene().path);
            EditorGUILayout.LabelField("Play mode", EditorApplication.isPlaying ? "Playing" : "Stopped");
            EditorGUILayout.LabelField("Compilation", EditorApplication.isCompiling ? "Compiling" : "Idle");
        }
    }
}
