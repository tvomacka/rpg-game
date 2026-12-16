using System;
using System.IO;
using UnityEditor;
using UnityEditorInternal;
using UnityEngine;

namespace CaseEditor
{
    /// <summary>
    /// A screenshot of the case report window on one tab, from the command line (#70). Batch mode shows no windows, so
    /// this runs in a normal editor that quits when done:
    /// <c>Unity.exe -projectPath . -executeMethod CaseEditor.CaseReportCapture.FromCommandLine -captureTab Graph -captureFile shot.png</c>.
    /// On the graph, <c>-captureMiss &lt;node id&gt;</c> (e.g. <c>p:Desk</c>) takes a place or clue away first, and
    /// <c>-captureSkillOff &lt;skill&gt;</c> unticks a skill. It reads the screen, so the desktop must be unlocked and the
    /// window not covered.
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
                    float scale = EditorGUIUtility.pixelsPerPoint;
                    Rect r = window.position;
                    int w = (int)(r.width * scale), h = (int)(r.height * scale);
                    Color[] pixels = InternalEditorUtility.ReadScreenPixel(r.position * scale, w, h);
                    var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
                    tex.SetPixels(pixels);
                    tex.Apply();
                    Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(file)));
                    File.WriteAllBytes(file, tex.EncodeToPNG());
                    Debug.Log($"[CaseReportCapture] {tab} written to {file} ({w}x{h})");
                    EditorApplication.Exit(0);
                }
                catch (Exception e)
                {
                    Debug.LogException(e);
                    EditorApplication.Exit(1);
                }
            }
        }

        private static string Arg(string name)
        {
            string[] args = Environment.GetCommandLineArgs();
            int i = Array.IndexOf(args, name);
            return i >= 0 && i + 1 < args.Length ? args[i + 1] : null;
        }
    }
}
