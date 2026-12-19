using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public class RoomGeneratorWindow : EditorWindow
{
	private const string PrefabFolder = "Assets/_Game_/Prefabs/Architecture/";
	private const string PrefsKey = "RoomGeneratorWindow.Settings";

	[Serializable]
	private class PrefsData
	{
		public string roomName = "Room";
		public Vector2Int originCell = Vector2Int.zero;
		public Vector2Int sizeCells = new Vector2Int(4, 4);
		public float height;
		public string floorPrefabPath = PrefabFolder + "LD_floorFull.prefab";
		public string wallPrefabPath = PrefabFolder + "LD_wall.prefab";
		public string doorwayPrefabPath = PrefabFolder + "LD_wallDoorway.prefab";
		public Vector3 floorOffset;
		public Vector3 wallOffset;
		public float wallYawOffset;
		public float doorDetectionRadius = 1.5f;
	}

	private Vector2 scrollPosition;
	private LevelGrid levelGrid;
	private string roomName = "Room";
	private Vector2Int originCell = Vector2Int.zero;
	private Vector2Int sizeCells = new Vector2Int(4, 4);
	private float height;
	private GameObject floorPrefab;
	private GameObject wallPrefab;
	private GameObject doorwayPrefab;
	private Transform parentTransform;
	private float doorDetectionRadius = 1.5f;
	private Vector3 floorOffset;
	private Vector3 wallOffset;
	private float wallYawOffset;
	private GameObject lastGenerated;
	private List<Vector3> doorPositions = new List<Vector3>();

	[MenuItem("Tools/Level/Room Generator")]
	private static void OpenWindow() => GetWindow<RoomGeneratorWindow>("Room Generator");

	private void OnEnable()
	{
		var data = EditorPrefs.HasKey(PrefsKey)
			? JsonUtility.FromJson<PrefsData>(EditorPrefs.GetString(PrefsKey))
			: new PrefsData();
		if (data == null) data = new PrefsData();

		roomName = data.roomName ?? "Room";
		originCell = data.originCell;
		sizeCells = Vector2Int.Max(data.sizeCells, Vector2Int.one);
		height = data.height;
		floorOffset = data.floorOffset;
		wallOffset = data.wallOffset;
		wallYawOffset = data.wallYawOffset;
		doorDetectionRadius = data.doorDetectionRadius;
		floorPrefab = LoadPrefab(data.floorPrefabPath);
		wallPrefab = LoadPrefab(data.wallPrefabPath);
		doorwayPrefab = LoadPrefab(data.doorwayPrefabPath);
	}

	private void SavePrefs()
	{
		var data = new PrefsData
		{
			roomName = roomName,
			originCell = originCell,
			sizeCells = sizeCells,
			height = height,
			floorPrefabPath = GetPrefabPath(floorPrefab),
			wallPrefabPath = GetPrefabPath(wallPrefab),
			doorwayPrefabPath = GetPrefabPath(doorwayPrefab),
			floorOffset = floorOffset,
			wallOffset = wallOffset,
			wallYawOffset = wallYawOffset,
			doorDetectionRadius = doorDetectionRadius
		};
		EditorPrefs.SetString(PrefsKey, JsonUtility.ToJson(data));
	}

	private static GameObject LoadPrefab(string path) => string.IsNullOrEmpty(path)
		? null
		: AssetDatabase.LoadAssetAtPath<GameObject>(path);

	private static string GetPrefabPath(GameObject prefab) => prefab
		? AssetDatabase.GetAssetPath(prefab)
		: string.Empty;

	private void OnGUI()
	{
		scrollPosition = EditorGUILayout.BeginScrollView(scrollPosition);
		levelGrid = (LevelGrid)EditorGUILayout.ObjectField("Level Grid", levelGrid, typeof(LevelGrid), true);
		if (!levelGrid) levelGrid = Utils.FindFirstObject<LevelGrid>();
		if (!levelGrid)
		{
			EditorGUILayout.HelpBox("No LevelGrid found. Open a level scene first (e.g. [Scenes]/Levels/Level_0).", MessageType.Warning);
			return;
		}

		EditorGUILayout.LabelField("Grid", $"cellSize {levelGrid.CellSize}");
		EditorGUI.BeginChangeCheck();
		roomName = EditorGUILayout.TextField("Room Name", roomName);
		originCell = EditorGUILayout.Vector2IntField("Origin Cell", originCell);
		sizeCells = EditorGUILayout.Vector2IntField("Size (cells)", sizeCells);
		sizeCells = Vector2Int.Max(sizeCells, Vector2Int.one);
		height = EditorGUILayout.FloatField("Height Offset", height);

		EditorGUILayout.Space();
		floorPrefab = (GameObject)EditorGUILayout.ObjectField("Floor Prefab", floorPrefab, typeof(GameObject), false);
		wallPrefab = (GameObject)EditorGUILayout.ObjectField("Wall Prefab", wallPrefab, typeof(GameObject), false);
		doorwayPrefab = (GameObject)EditorGUILayout.ObjectField("Doorway Prefab", doorwayPrefab, typeof(GameObject), false);
		floorOffset = EditorGUILayout.Vector3Field("Floor Offset (local)", floorOffset);
		wallOffset = EditorGUILayout.Vector3Field("Wall Offset (local)", wallOffset);
		wallYawOffset = EditorGUILayout.FloatField("Wall Yaw Offset", wallYawOffset);
		doorDetectionRadius = EditorGUILayout.FloatField("Door Detection Radius", doorDetectionRadius);
		if (EditorGUI.EndChangeCheck()) SavePrefs();

		parentTransform = (Transform)EditorGUILayout.ObjectField("Parent (optional)", parentTransform, typeof(Transform), true);
		
		EditorGUILayout.EndScrollView();
		
		EditorGUILayout.Space();
		using (new EditorGUI.DisabledScope(!floorPrefab || !wallPrefab))
		{
			if (GUILayout.Button("Generate Room")) Generate();
		}
		using (new EditorGUI.DisabledScope(!lastGenerated))
		{
			if (GUILayout.Button("Clear Last Generated")) ClearLast();
		}
	}

	private void Generate()
	{
		Undo.SetCurrentGroupName("Generate Room " + roomName);
		var group = Undo.GetCurrentGroup();
		doorPositions = FindDoorPositions();

		var root = new GameObject(roomName);
		Undo.RegisterCreatedObjectUndo(root, "Generate Room");
		var targetScene = parentTransform ? parentTransform.gameObject.scene : levelGrid.gameObject.scene;
		SceneManager.MoveGameObjectToScene(root, targetScene);
		if (parentTransform) root.transform.SetParent(parentTransform, true);

		for (int x = 0; x < sizeCells.x; x++)
		{
			for (int z = 0; z < sizeCells.y; z++)
			{
				var cell = new Vector3Int(originCell.x + x, 0, originCell.y + z);
				var world = levelGrid.CellToWorld(cell) + Vector3.up * height;
				Spawn(floorPrefab, world, 0f, floorOffset, root.transform);

				TrySpawnWall(cell, new Vector3Int(-1, 0, 0), 90f, root.transform);
				TrySpawnWall(cell, new Vector3Int(1, 0, 0), 270f, root.transform);
				TrySpawnWall(cell, new Vector3Int(0, 0, -1), 0f, root.transform);
				TrySpawnWall(cell, new Vector3Int(0, 0, 1), 180f, root.transform);
			}
		}

		Undo.CollapseUndoOperations(group);
		EditorSceneManager.MarkSceneDirty(root.scene);
		Selection.activeGameObject = root;
		lastGenerated = root;
	}

	private void TrySpawnWall(Vector3Int cell, Vector3Int direction, float baseYaw, Transform root)
	{
		var neighbor = cell + direction;
		var inside = neighbor.x >= originCell.x && neighbor.x < originCell.x + sizeCells.x
			&& neighbor.z >= originCell.y && neighbor.z < originCell.y + sizeCells.y;
		if (inside) return;

		var world = (levelGrid.CellToWorld(cell) + levelGrid.CellToWorld(neighbor)) * 0.5f
			+ Vector3.up * height;
		var prefab = wallPrefab;
		if (doorwayPrefab && doorPositions.Any(d => Vector3.Distance(d, world) <= doorDetectionRadius))
			prefab = doorwayPrefab;
		Spawn(prefab, world, baseYaw + wallYawOffset, wallOffset, root);
	}

	private GameObject Spawn(GameObject prefab, Vector3 world, float yaw, Vector3 localOffset, Transform root)
	{
		var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
		Undo.RegisterCreatedObjectUndo(instance, "Generate Room");
		SceneManager.MoveGameObjectToScene(instance, root.gameObject.scene);
		instance.transform.SetParent(root, true);
		var rotation = Quaternion.Euler(0f, yaw, 0f) * prefab.transform.rotation;
		var target = world + rotation * localOffset;
		instance.transform.rotation = rotation;
		instance.transform.position = target;
		if (TryGetMeshBounds(instance, out var bounds))
		{
			var correction = target - bounds.center;
			correction.y = 0f;
			instance.transform.position += correction;
		}
		return instance;
	}

	private static bool TryGetMeshBounds(GameObject instance, out Bounds bounds)
	{
		var renderers = instance.GetComponentsInChildren<MeshRenderer>();
		if (renderers.Length == 0)
		{
			bounds = default;
			return false;
		}
		bounds = renderers[0].bounds;
		for (int i = 1; i < renderers.Length; i++)
			bounds.Encapsulate(renderers[i].bounds);
		return true;
	}

	private List<Vector3> FindDoorPositions()
	{
		return Utils.FindObjects<PropComponent>()
			.Where(p => p.CompareTag(Tags.TagDoor))
			.Select(p => p.transform.position)
			.ToList();
	}

	private void ClearLast()
	{
		if (!lastGenerated) return;
		Undo.DestroyObjectImmediate(lastGenerated);
		lastGenerated = null;
	}
}
