using UnityEditor;
using UnityEngine;

public class LevelGridSnapWindow : EditorWindow
{
	private const int MaxDrawRadius = 100;

	private LevelGrid levelGrid;
	private bool snapY;
	private bool drawGrid;
	private Vector3 centerOffset;
	private int subdivisionCount = 1;
	private float rotateStep = 90f;

	[MenuItem("Tools/Level/Grid Snap")]
	private static void OpenWindow() => GetWindow<LevelGridSnapWindow>("Grid Snap");

	private void OnEnable() => SceneView.duringSceneGui += OnSceneGUI;

	private void OnDisable()
	{
		SceneView.duringSceneGui -= OnSceneGUI;
		SceneView.RepaintAll();
	}

	private void OnSceneGUI(SceneView sceneView)
	{
		if (!drawGrid || !levelGrid || Event.current.type != EventType.Repaint) return;
		var cellSize = levelGrid.CellSize;
		if (cellSize <= 0f) return;
		var subdivisions = Mathf.Max(1, subdivisionCount);
		var step = cellSize / subdivisions;

		var center = levelGrid.CellToWorld(levelGrid.WorldToCell(sceneView.pivot - centerOffset)) + centerOffset;
		var camera = sceneView.camera;
		var distance = Vector3.Distance(camera.transform.position, sceneView.pivot);
		var visibleHeight = camera.orthographic
			? camera.orthographicSize * 2f
			: 2f * distance * Mathf.Tan(camera.fieldOfView * 0.5f * Mathf.Deg2Rad);
		var visibleWidth = visibleHeight * camera.aspect;
		var visibleRadius = Mathf.Sqrt(visibleWidth * visibleWidth + visibleHeight * visibleHeight) * 0.5f;
		var radius = Mathf.Clamp(Mathf.CeilToInt(visibleRadius / step) + 1, 1, MaxDrawRadius);
		var extent = (radius + 0.5f * subdivisions) * step;

		var previousColor = Handles.color;
		var majorColor = new Color(0f, 1f, 0f, 0.35f);
		var minorColor = new Color(0f, 1f, 0f, 0.15f);
		for (int i = -radius; i <= radius + 1; i++)
		{
			var offset = (i - 0.5f * subdivisions) * step;
			var x = center.x + offset;
			var z = center.z + offset;
			Handles.color = i % subdivisions == 0 ? majorColor : minorColor;
			Handles.DrawLine(new Vector3(x, center.y, center.z - extent), new Vector3(x, center.y, center.z + extent));
			Handles.DrawLine(new Vector3(center.x - extent, center.y, z), new Vector3(center.x + extent, center.y, z));
		}
		Handles.color = previousColor;
	}

	private void OnGUI()
	{
		levelGrid = (LevelGrid)EditorGUILayout.ObjectField("Level Grid", levelGrid, typeof(LevelGrid), true);
		if (!levelGrid) levelGrid = Utils.FindFirstObject<LevelGrid>();
		if (!levelGrid)
		{
			EditorGUILayout.HelpBox("No LevelGrid found. Open a level scene first (e.g. [Scenes]/Levels/Level_0).", MessageType.Warning);
			return;
		}

		EditorGUI.BeginChangeCheck();
		var newCellSize = EditorGUILayout.FloatField("Cell Size", levelGrid.CellSize);
		if (EditorGUI.EndChangeCheck())
		{
			Undo.RecordObject(levelGrid, "Change Cell Size");
			Undo.RecordObject(levelGrid.GetComponent<Grid>(), "Change Cell Size");
			levelGrid.CellSize = newCellSize;
			SceneView.RepaintAll();
		}
		EditorGUI.BeginChangeCheck();
		subdivisionCount = Mathf.Max(1, EditorGUILayout.IntField("Subdivision Count", subdivisionCount));
		if (EditorGUI.EndChangeCheck()) SceneView.RepaintAll();
		EditorGUI.BeginChangeCheck();
		centerOffset = EditorGUILayout.Vector3Field("Center Offset", centerOffset);
		if (EditorGUI.EndChangeCheck()) SceneView.RepaintAll();
		var drawGridEnabled = EditorGUILayout.Toggle("Draw Grid", drawGrid);
		if (drawGridEnabled != drawGrid)
		{
			drawGrid = drawGridEnabled;
			SceneView.RepaintAll();
		}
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
			t.position = SnapToGrid(t.position);
		}
		Undo.CollapseUndoOperations(group);
	}

	private Vector3 SnapToGrid(Vector3 world)
	{
		var subdivisions = Mathf.Max(1, subdivisionCount);
		var step = levelGrid.CellSize / subdivisions;
		var relative = world - centerOffset;
		var cellCenter = levelGrid.SnapToWorld(relative);
		var snapped = new Vector3(
			SnapAxis(relative.x, cellCenter.x, step, subdivisions),
			cellCenter.y,
			SnapAxis(relative.z, cellCenter.z, step, subdivisions)) + centerOffset;
		if (!snapY) snapped.y = world.y;
		return snapped;
	}

	private static float SnapAxis(float value, float cellCenter, float step, int subdivisions)
	{
		var index = Mathf.FloorToInt((value - cellCenter) / step + 0.5f * subdivisions);
		index = Mathf.Clamp(index, 0, subdivisions - 1);
		return cellCenter + (index - 0.5f * (subdivisions - 1)) * step;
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
