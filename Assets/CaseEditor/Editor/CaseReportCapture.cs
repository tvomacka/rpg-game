using System;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEngine;

namespace CaseEditor
{
    /// <summary>
    /// A screenshot of the case report window on one tab, from the command line (#70). Batch mode shows no windows, so
    /// this runs in a normal editor that quits when done:
    /// <c>Unity.exe -projectPath . -executeMethod CaseEditor.CaseReportCapture.FromCommandLine -captureTab Graph -captureFile shot.png</c>.
    /// On the graph, <c>-captureMiss &lt;node id&gt;</c> (e.g. <c>p:Desk</c>) takes a place or clue away first, and
    /// <c>-captureSkillOff &lt;skill&gt;</c> unticks a skill, and <c>-captureSelect &lt;node id&gt;</c> selects a node. It reads the window's own buffer, not the screen.
    /// </summary>
    public static class CaseReportCapture
    {
        public static void FromCommandLine()
        {
            string tab = Arg("-captureTab") ?? CaseGraph.Title, file = Arg("-captureFile") ?? "TestResults/CaseReport-window.png";
            var window = EditorWindow.GetWindow<CaseReportWindow>("Case Report");
            window.position = new Rect(60, 60, 1500, 1000);
            window.Focus();
            int frames = 0;
            EditorApplication.update += Tick;

            void Tick()
            {
                if (++frames == 30)
                {
                    window.ShowTab(tab);
                    if (Arg("-captureSkillOff") is { } skill) window.GraphView.SetSkill(skill, false);
                    if (Arg("-captureSelect") is { } selected) window.GraphView.ClickNode(selected);
                    if (Arg("-captureMiss") is { } missed)
                    {
                        window.GraphView.SetMissMode(true);
                        window.GraphView.ClickNode(missed);
                    }
                }

                if (frames < 120)
                {
                    window.Repaint();
                    return;
                }

                EditorApplication.update -= Tick;
                try
                {
                    Texture2D tex = Grab(window);
                    Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(file)));
                    File.WriteAllBytes(file, tex.EncodeToPNG());
                    Debug.Log($"[CaseReportCapture] {tab} written to {file} ({tex.width}x{tex.height})");
                    EditorApplication.Exit(0);
                }
                catch (Exception e)
                {
                    Debug.LogException(e);
                    EditorApplication.Exit(1);
                }
            }
        }

        /// <summary>
        /// The window's own pixels, from its view's buffer rather than the screen, so whatever covers it on the desktop
        /// is never captured. Unity has no public call for it; this uses the internal <c>GUIView.GrabPixels</c>.
        /// </summary>
        private static Texture2D Grab(EditorWindow window)
        {
            object view = typeof(EditorWindow).GetField("m_Parent", BindingFlags.Instance | BindingFlags.NonPublic)?.GetValue(window)
                          ?? throw new InvalidOperationException("The window has no view to read.");
            MethodInfo grab = view.GetType().GetMethod("GrabPixels", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public)
                              ?? throw new InvalidOperationException("This Unity has no GUIView.GrabPixels.");
            float scale = EditorGUIUtility.pixelsPerPoint;
            int w = (int)(window.position.width * scale), h = (int)(window.position.height * scale);
            var rt = new RenderTexture(w, h, 0, RenderTextureFormat.ARGB32);
            grab.Invoke(view, new object[] { rt, new Rect(0, 0, w, h) });
            RenderTexture previous = RenderTexture.active;
            RenderTexture.active = rt;
            var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            // The view's buffer comes upside down.
            Color[] pixels = tex.GetPixels(), flipped = new Color[pixels.Length];
            for (int y = 0; y < h; y++) Array.Copy(pixels, y * w, flipped, (h - 1 - y) * w, w);
            tex.SetPixels(flipped);
            tex.Apply();
            RenderTexture.active = previous;
            rt.Release();
            return tex;
        }

        private static string Arg(string name)
        {
            string[] args = Environment.GetCommandLineArgs();
            int i = Array.IndexOf(args, name);
            return i >= 0 && i + 1 < args.Length ? args[i + 1] : null;
        }
    }
}
