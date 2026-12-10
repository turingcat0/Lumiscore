using System.Collections.Generic;
using Lumiscore.Lighting;
using UnityEditor;
using UnityEditor.IMGUI.Controls;
using UnityEngine;

namespace Lumiscore.Editor.StageHierarchy
{
    internal sealed class StageHierarchyTreeItem : TreeViewItem
    {
        public GameObject GameObject { get; }
        public LightGroup GroupComponent { get; }
        public LightFixture FixtureComponent { get; }

        public bool IsGroup => GroupComponent != null;
        public bool IsFixture => FixtureComponent != null;

        public StageHierarchyTreeItem(int id, int depth, GameObject go, LightGroup group, LightFixture fixture)
            : base(id, depth, go != null ? go.name : string.Empty)
        {
            GameObject = go;
            GroupComponent = group;
            FixtureComponent = fixture;
        }
    }

    internal sealed class StageHierarchyTreeView : TreeView
    {
        private const string GenericDragKey = "LumiscoreStageHierarchyDrag";

        private StageController _controller;

        public StageHierarchyTreeView(TreeViewState state)
            : base(state)
        {
            showAlternatingRowBackgrounds = true;
            showBorder = true;
            rowHeight = 20f;
        }

        public void SetController(StageController controller)
        {
            _controller = controller;
            Reload();
        }

        protected override TreeViewItem BuildRoot()
        {
            var root = new TreeViewItem(0, -1, "Root");
            if (_controller == null)
            {
                root.children = new List<TreeViewItem>();
                return root;
            }

            var items = new List<TreeViewItem>();
            BuildChildrenRecursive(_controller.transform, 0, items);
            SetupParentsAndChildrenFromDepths(root, items);
            return root;
        }

        protected override void RowGUI(RowGUIArgs args)
        {
            var item = args.item as StageHierarchyTreeItem;
            if (item == null || item.GameObject == null)
            {
                base.RowGUI(args);
                return;
            }

            Rect rect = args.rowRect;
            float indent = GetContentIndent(item);
            rect.x += indent;
            rect.width -= indent;

            string badge = GetBadgeText(item);
            float badgeWidth = string.IsNullOrEmpty(badge) ? 0f : EditorStyles.miniLabel.CalcSize(new GUIContent(badge)).x + 8f;

            Rect labelRect = new Rect(rect.x, rect.y, Mathf.Max(40f, rect.width - badgeWidth), rect.height);
            GUIContent iconContent = item.IsGroup
                ? EditorGUIUtility.IconContent("Folder Icon")
                : EditorGUIUtility.IconContent("Spotlight Icon");
            iconContent.text = item.displayName;
            EditorGUI.LabelField(labelRect, iconContent);

            if (!string.IsNullOrEmpty(badge))
            {
                Rect badgeRect = new Rect(rect.xMax - badgeWidth, rect.y, badgeWidth, rect.height);
                Color prevColor = GUI.contentColor;
                if (item.IsFixture && item.FixtureComponent.Driver == null)
                {
                    GUI.contentColor = new Color(1f, 0.78f, 0.3f);
                }
                else
                {
                    GUI.contentColor = new Color(0.65f, 0.65f, 0.65f);
                }

                EditorGUI.LabelField(badgeRect, badge, EditorStyles.miniLabel);
                GUI.contentColor = prevColor;
            }
        }

        protected override void SelectionChanged(IList<int> selectedIds)
        {
            var objects = new List<UnityEngine.Object>(selectedIds.Count);
            for (int i = 0; i < selectedIds.Count; i++)
            {
                if (FindItem(selectedIds[i], rootItem) is StageHierarchyTreeItem item && item.GameObject != null)
                {
                    objects.Add(item.GameObject);
                }
            }

            if (objects.Count > 0)
            {
                Selection.objects = objects.ToArray();
            }
        }

        protected override bool CanStartDrag(CanStartDragArgs args)
        {
            return args.draggedItemIDs != null && args.draggedItemIDs.Count > 0;
        }

        protected override void SetupDragAndDrop(SetupDragAndDropArgs args)
        {
            var draggedObjects = new List<UnityEngine.Object>();
            var draggedTransforms = new List<Transform>();

            for (int i = 0; i < args.draggedItemIDs.Count; i++)
            {
                if (!(FindItem(args.draggedItemIDs[i], rootItem) is StageHierarchyTreeItem item) || item.GameObject == null)
                {
                    continue;
                }

                draggedTransforms.Add(item.GameObject.transform);

                // Expose LightGroup (or LightFixture) as the Unity DragAndDrop object reference
                // so dropping directly onto Unity Timeline binds the component natively.
                if (item.IsGroup)
                {
                    draggedObjects.Add(item.GroupComponent);
                }
                else if (item.IsFixture)
                {
                    draggedObjects.Add(item.FixtureComponent);
                }
                else
                {
                    draggedObjects.Add(item.GameObject);
                }
            }

            if (draggedObjects.Count == 0)
            {
                return;
            }

            DragAndDrop.PrepareStartDrag();
            DragAndDrop.objectReferences = draggedObjects.ToArray();
            DragAndDrop.SetGenericData(GenericDragKey, draggedTransforms);

            string title = draggedObjects.Count == 1 ? draggedObjects[0].name : $"{draggedObjects.Count} Stage Nodes";
            DragAndDrop.StartDrag(title);
        }

        protected override DragAndDropVisualMode HandleDragAndDrop(DragAndDropArgs args)
        {
            if (_controller == null)
            {
                return DragAndDropVisualMode.None;
            }

            var draggedTransforms = DragAndDrop.GetGenericData(GenericDragKey) as List<Transform>;
            if (draggedTransforms == null || draggedTransforms.Count == 0)
            {
                return DragAndDropVisualMode.None;
            }

            Transform newParent = ResolveDropParent(args.parentItem);
            if (newParent == null)
            {
                return DragAndDropVisualMode.Rejected;
            }

            // Reject dropping a parent into its own descendant or dropping onto a LightFixture leaf
            if (newParent.GetComponent<LightFixture>() != null)
            {
                return DragAndDropVisualMode.Rejected;
            }

            for (int i = 0; i < draggedTransforms.Count; i++)
            {
                Transform dragged = draggedTransforms[i];
                if (dragged == null || dragged == newParent || newParent.IsChildOf(dragged))
                {
                    return DragAndDropVisualMode.Rejected;
                }
            }

            if (!args.performDrop)
            {
                return DragAndDropVisualMode.Move;
            }

            int insertIndex = args.dragAndDropPosition == DragAndDropPosition.BetweenItems
                ? Mathf.Clamp(args.insertAtIndex, 0, newParent.childCount)
                : newParent.childCount;

            Undo.IncrementCurrentGroup();
            int undoGroup = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName("Reorder Stage Hierarchy");

            for (int i = 0; i < draggedTransforms.Count; i++)
            {
                Transform dragged = draggedTransforms[i];
                bool sameParent = dragged.parent == newParent;
                int oldIndex = sameParent ? dragged.GetSiblingIndex() : -1;

                if (!sameParent)
                {
                    Undo.SetTransformParent(dragged, newParent, "Reparent Stage Node");
                }

                int targetIndex = sameParent && oldIndex < insertIndex ? insertIndex - 1 : insertIndex;
                targetIndex = Mathf.Clamp(targetIndex, 0, Mathf.Max(0, newParent.childCount - 1));
                dragged.SetSiblingIndex(targetIndex);
                insertIndex = targetIndex + 1;
            }

            Undo.CollapseUndoOperations(undoGroup);
            _controller.InvalidateCache();
            Reload();
            return DragAndDropVisualMode.Move;
        }

        private Transform ResolveDropParent(TreeViewItem parentItem)
        {
            if (parentItem == null || parentItem == rootItem)
            {
                return _controller != null ? _controller.transform : null;
            }

            if (parentItem is StageHierarchyTreeItem stageItem && stageItem.GameObject != null)
            {
                return stageItem.GameObject.transform;
            }

            return null;
        }

        private static void BuildChildrenRecursive(Transform parent, int depth, List<TreeViewItem> output)
        {
            int childCount = parent.childCount;
            for (int i = 0; i < childCount; i++)
            {
                Transform child = parent.GetChild(i);
                GameObject go = child.gameObject;

                LightGroup group = go.GetComponent<LightGroup>();
                if (group != null)
                {
                    output.Add(new StageHierarchyTreeItem(go.GetInstanceID(), depth, go, group, null));
                    BuildChildrenRecursive(child, depth + 1, output);
                    continue;
                }

                LightFixture fixture = go.GetComponent<LightFixture>();
                if (fixture != null)
                {
                    output.Add(new StageHierarchyTreeItem(go.GetInstanceID(), depth, go, null, fixture));
                    continue;
                }

                // Transparent organizational folder: continue scanning its children at same depth
                BuildChildrenRecursive(child, depth, output);
            }
        }

        private static string GetBadgeText(StageHierarchyTreeItem item)
        {
            if (item.IsGroup)
            {
                return item.GroupComponent.Layout != null
                    ? item.GroupComponent.Layout.GetType().Name.Replace("LightLayout", string.Empty)
                    : string.Empty;
            }

            if (item.IsFixture)
            {
                return item.FixtureComponent.Driver != null
                    ? item.FixtureComponent.Driver.GetType().Name
                    : "Unbound";
            }

            return string.Empty;
        }
    }
}
