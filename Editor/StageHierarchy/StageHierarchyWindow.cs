using System.Collections.Generic;
using Lumiscore.Lighting;
using UnityEditor;
using UnityEditor.IMGUI.Controls;
using UnityEngine;

namespace Lumiscore.Editor.StageHierarchy
{
    /// <summary>
    /// Dockable Editor window displaying only the Lumiscore <see cref="LightGroup"/> /
    /// <see cref="LightFixture"/> hierarchy under a <see cref="StageController"/>, supporting
    /// drag-and-drop reordering and direct drag-to-Timeline group expansion.
    /// </summary>
    public sealed class StageHierarchyWindow : EditorWindow
    {
        [SerializeField] private TreeViewState _treeViewState;

        private StageHierarchyTreeView _treeView;
        private SearchField _searchField;
        private StageController _controller;

        [MenuItem("Window/Lumiscore/Stage Hierarchy")]
        public static void Open()
        {
            StageHierarchyWindow window = GetWindow<StageHierarchyWindow>("Stage Hierarchy");
            window.minSize = new Vector2(240f, 200f);
            window.Show();
        }

        private void OnEnable()
        {
            if (_treeViewState == null)
            {
                _treeViewState = new TreeViewState();
            }

            _treeView = new StageHierarchyTreeView(_treeViewState);
            _searchField = new SearchField();
            _searchField.downOrUpArrowKeyPressed += _treeView.SetFocusAndEnsureSelectedItem;

            EditorApplication.hierarchyChanged += HandleSceneChanged;
            Undo.undoRedoPerformed += HandleSceneChanged;

            ResolveController();
            _treeView.SetController(_controller);
        }

        private void OnDisable()
        {
            EditorApplication.hierarchyChanged -= HandleSceneChanged;
            Undo.undoRedoPerformed -= HandleSceneChanged;
        }

        private void OnGUI()
        {
            DrawToolbar();

            if (_controller == null)
            {
                EditorGUILayout.HelpBox("No StageController found in the active scene.", MessageType.Info);
                return;
            }

            Rect treeRect = GUILayoutUtility.GetRect(0f, 100000f, 0f, 100000f);
            _treeView.OnGUI(treeRect);
        }

        private void DrawToolbar()
        {
            EditorGUILayout.BeginHorizontal(EditorStyles.toolbar);

            StageController[] controllers = FindObjectsOfType<StageController>(true);
            if (controllers.Length > 0)
            {
                if (_controller == null)
                {
                    _controller = controllers[0];
                    _treeView.SetController(_controller);
                }

                var names = new string[controllers.Length];
                int currentIndex = 0;
                for (int i = 0; i < controllers.Length; i++)
                {
                    names[i] = controllers[i].name;
                    if (controllers[i] == _controller)
                    {
                        currentIndex = i;
                    }
                }

                int nextIndex = EditorGUILayout.Popup(currentIndex, names, EditorStyles.toolbarPopup, GUILayout.Width(140f));
                if (nextIndex != currentIndex)
                {
                    _controller = controllers[nextIndex];
                    _treeView.SetController(_controller);
                }
            }

            _treeView.searchString = _searchField.OnToolbarGUI(_treeView.searchString);
            EditorGUILayout.EndHorizontal();
        }

        private void ResolveController()
        {
            if (_controller != null)
            {
                return;
            }

            _controller = FindObjectOfType<StageController>(true);
        }

        private void HandleSceneChanged()
        {
            ResolveController();
            if (_treeView != null)
            {
                _treeView.SetController(_controller);
            }

            Repaint();
        }
    }
}
