using UnityEditor;
using UnityEngine;

public class LevelGridSnapWindow : EditorWindow
{
	private LevelGrid levelGrid;
	private bool snapY;
	private float rotateStep = 90f;

	[MenuItem("Tools/Level/Grid Snap")]
	private static void OpenWindow() => GetWindow<LevelGridSnapWindow>("Grid Snap");

	private void OnGUI()
	{
		levelGrid = (LevelGrid)EditorGUILayout.ObjectField("Level Grid", levelGrid, typeof(LevelGrid), true);
		if (!levelGrid) levelGrid = Utils.FindFirstObject<LevelGrid>();
		if (!levelGrid)
		{
			EditorGUILayout.HelpBox("No LevelGrid found. Open a level scene first (e.g. [Scenes]/Levels/Level_0).", MessageType.Warning);
			return;
		}

		EditorGUILayout.LabelField("Grid", $"cellSize {levelGrid.CellSize}, extends {levelGrid.Extends}");
		snapY = EditorGUILayout.Toggle("Snap Y", snapY);
		rotateStep = EditorGUILayout.FloatField("Rotate Step", rotateStep);

		EditorGUILayout.Space();
		var selection = Selection.transforms;
		using (new EditorGUI.DisabledScope(selection.Length == 0))
		{
			if (GUILayout.Button($"Snap Selection ({selection.Length})")) SnapSelection(selection);
			if (GUILayout.Button($"Rotate +{rotateStep}")) RotateSelection(selection, rotateStep);
			if (GUILayout.Button($"Rotate -{rotateStep}")) RotateSelection(selection, -rotateStep);
		}
	}

	private void SnapSelection(Transform[] selection)
	{
		Undo.SetCurrentGroupName("Snap To Grid");
		var group = Undo.GetCurrentGroup();
		foreach (var t in selection)
		{
			Undo.RecordObject(t, "Snap To Grid");
			var snapped = levelGrid.SnapToWorld(t.position);
			if (!snapY) snapped.y = t.position.y;
			t.position = snapped;
		}
		Undo.CollapseUndoOperations(group);
	}

	private void RotateSelection(Transform[] selection, float angle)
	{
		Undo.SetCurrentGroupName("Rotate Selection");
		var group = Undo.GetCurrentGroup();
		foreach (var t in selection)
		{
			Undo.RecordObject(t, "Rotate Selection");
			t.Rotate(Vector3.up, angle, Space.World);
		}
		Undo.CollapseUndoOperations(group);
	}
}
