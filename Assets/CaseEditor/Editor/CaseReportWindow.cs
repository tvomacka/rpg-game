using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace CaseEditor
{
    /// <summary>
    /// Tools › Case Report (#66): the chosen case's report, one view at a time, and "Export to HTML". Read-only; the
    /// case is read again with Refresh. The cases come from every <see cref="ICaseSource"/> in the project.
    /// The tables are IMGUI; the Graph tab (#70) is UI Toolkit (<see cref="CaseGraphView"/>), so the window is UI Toolkit
    /// with the IMGUI parts in containers.
    /// </summary>
    public sealed class CaseReportWindow : EditorWindow
    {
        private readonly List<(ICaseSource Source, string Id, string Title)> _cases = new();
        private int _caseIndex;
        private int _view;
        private Vector2 _scroll;
        private CaseModel _model;
        private List<CaseFinding> _findings;
        private List<ReportSection> _sections;
        private string _error;
        private GUIStyle _cell, _header;
        private CaseGraphView _graphView;
        private IMGUIContainer _body;

        /// <summary>The Graph tab's view, for the screenshot.</summary>
        public CaseGraphView GraphView => _graphView;

        [MenuItem("Tools/Case Report")]
        public static void Open() => GetWindow<CaseReportWindow>("Case Report");

        private void OnEnable() => FindCases();

        private void CreateGUI()
        {
            rootVisualElement.Add(new IMGUIContainer(DrawHeader));
            _body = new IMGUIContainer(DrawBody) { style = { flexGrow = 1 } };
            rootVisualElement.Add(_body);
            _graphView = new CaseGraphView();
            rootVisualElement.Add(_graphView);
            ShowGraph();
        }

        /// <summary>The tabs: the report's views, with the graph after the checks (as in the export).</summary>
        private List<string> Tabs()
        {
            var tabs = _sections.Select(s => s.Title).ToList();
            tabs.Insert(1, CaseGraph.Title);
            return tabs;
        }

        private bool OnGraph => _sections != null && Tabs()[Mathf.Clamp(_view, 0, Tabs().Count - 1)] == CaseGraph.Title;

        /// <summary>Opens a tab by its title, for the screenshot and for tests.</summary>
        public void ShowTab(string title)
        {
            if (_sections == null) return;
            _view = Math.Max(0, Tabs().IndexOf(title));
            ShowGraph();
            Repaint();
        }

        private void ShowGraph()
        {
            if (_graphView == null) return;
            bool on = OnGraph;
            _graphView.style.display = on ? DisplayStyle.Flex : DisplayStyle.None;
            _body.style.display = on ? DisplayStyle.None : DisplayStyle.Flex;
            if (on && _model != null && _graphView.userData != _model)
            {
                _graphView.userData = _model;
                _graphView.Show(CaseGraph.Build(_model, _findings));
            }
        }

        private void FindCases()
        {
            _cases.Clear();
            foreach (Type t in TypeCache.GetTypesDerivedFrom<ICaseSource>().Where(t => !t.IsAbstract && t.GetConstructor(Type.EmptyTypes) != null))
            {
                var source = (ICaseSource)Activator.CreateInstance(t);
                foreach ((string id, string title) in source.Cases()) _cases.Add((source, id, title));
            }

            _caseIndex = Mathf.Clamp(_caseIndex, 0, Math.Max(0, _cases.Count - 1));
            Load();
        }

        private void Load()
        {
            _model = null;
            _sections = null;
            _error = null;
            if (_cases.Count == 0) return;
            try
            {
                (ICaseSource source, string id, _) = _cases[_caseIndex];
                _model = source.Load(id);
                _findings = CaseChecks.Run(_model);
                _sections = CaseReport.Build(_model, _findings);
            }
            catch (Exception e)
            {
                _error = e.Message;
                Debug.LogException(e);
            }

            ShowGraph();
        }

        private void DrawHeader()
        {
            using (new EditorGUILayout.HorizontalScope(EditorStyles.toolbar))
            {
                if (_cases.Count == 0) GUILayout.Label("No cases: nothing implements ICaseSource.", EditorStyles.toolbarButton);
                else
                {
                    int picked = EditorGUILayout.Popup(_caseIndex, _cases.Select(c => $"{c.Title} ({c.Id})").ToArray(), EditorStyles.toolbarPopup, GUILayout.Width(260));
                    if (picked != _caseIndex)
                    {
                        _caseIndex = picked;
                        Load();
                    }
                }

                if (GUILayout.Button("Refresh", EditorStyles.toolbarButton, GUILayout.Width(70))) FindCases();
                GUILayout.FlexibleSpace();
                using (new EditorGUI.DisabledScope(_model == null))
                    if (GUILayout.Button("Export to HTML", EditorStyles.toolbarButton, GUILayout.Width(110))) Export();
            }

            if (_error != null)
            {
                EditorGUILayout.HelpBox("The case couldn't be read: " + _error, MessageType.Error);
                return;
            }

            if (_sections == null) return;
            int errors = _findings.Count(f => f.Severity == Severity.Error);
            EditorGUILayout.HelpBox($"{_model.Title}: {errors} error(s), {_findings.Count - errors} warning(s).",
                errors > 0 ? MessageType.Error : _findings.Count > 0 ? MessageType.Warning : MessageType.Info);
            int view = GUILayout.Toolbar(_view, Tabs().ToArray());
            if (view == _view) return;
            _view = view;
            ShowGraph();
        }

        private void DrawBody()
        {
            if (_sections == null || _error != null || OnGraph) return;
            _cell ??= new GUIStyle(EditorStyles.label) { wordWrap = true, richText = false };
            _header ??= new GUIStyle(EditorStyles.boldLabel) { wordWrap = true };
            string tab = Tabs()[Mathf.Clamp(_view, 0, Tabs().Count - 1)];
            ReportSection section = _sections.First(s => s.Title == tab);

            _scroll = EditorGUILayout.BeginScrollView(_scroll);
            EditorGUILayout.LabelField(section.Intro, EditorStyles.wordWrappedMiniLabel);
            EditorGUILayout.Space();
            DrawTable(section);
            EditorGUILayout.EndScrollView();
        }

        private void DrawTable(ReportSection s)
        {
            float width = (position.width - 30f) / s.Columns.Length;
            using (new EditorGUILayout.HorizontalScope())
                foreach (string h in s.Columns) GUILayout.Label(h, _header, GUILayout.Width(width));
            foreach (string[] row in s.Rows)
            {
                Rect line = EditorGUILayout.GetControlRect(false, 1f);
                EditorGUI.DrawRect(line, new Color(0.5f, 0.5f, 0.5f, 0.4f));
                using (new EditorGUILayout.HorizontalScope())
                    foreach (string cell in row) EditorGUILayout.SelectableLabel(cell, _cell, GUILayout.Width(width), GUILayout.Height(_cell.CalcHeight(new GUIContent(cell), width)));
            }
        }

        private void Export()
        {
            string path = EditorUtility.SaveFilePanel("Export case report", "", $"CaseReport-{_model.Id}.html", "html");
            if (string.IsNullOrEmpty(path)) return;
            File.WriteAllText(path, CaseReportHtml.Write(_model, _findings));
            EditorUtility.RevealInFinder(path);
        }
    }
}
