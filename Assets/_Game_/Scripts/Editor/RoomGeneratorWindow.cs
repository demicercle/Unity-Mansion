using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public class RoomGeneratorWindow : EditorWindow
{
	private const string PrefabFolder = "Assets/_Game_/Prefabs/Architecture/";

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
		floorPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabFolder + "LD_floorFull.prefab");
		wallPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabFolder + "LD_wall.prefab");
		doorwayPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabFolder + "LD_wallDoorway.prefab");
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

		EditorGUILayout.LabelField("Grid", $"cellSize {levelGrid.CellSize}, extends {levelGrid.Extends}");
		roomName = EditorGUILayout.TextField("Room Name", roomName);
		originCell = EditorGUILayout.Vector2IntField("Origin Cell", originCell);
		sizeCells = EditorGUILayout.Vector2IntField("Size (cells)", sizeCells);
		sizeCells = Vector2Int.Max(sizeCells, Vector2Int.one);
		height = EditorGUILayout.FloatField("Height Offset", height);

		EditorGUILayout.Space();
		floorPrefab = (GameObject)EditorGUILayout.ObjectField("Floor Prefab", floorPrefab, typeof(GameObject), false);
		wallPrefab = (GameObject)EditorGUILayout.ObjectField("Wall Prefab", wallPrefab, typeof(GameObject), false);
		doorwayPrefab = (GameObject)EditorGUILayout.ObjectField("Doorway Prefab", doorwayPrefab, typeof(GameObject), false);
		floorOffset = EditorGUILayout.Vector3Field("Floor Offset", floorOffset);
		wallOffset = EditorGUILayout.Vector3Field("Wall Offset", wallOffset);
		wallYawOffset = EditorGUILayout.FloatField("Wall Yaw Offset", wallYawOffset);
		doorDetectionRadius = EditorGUILayout.FloatField("Door Detection Radius", doorDetectionRadius);
		parentTransform = (Transform)EditorGUILayout.ObjectField("Parent (optional)", parentTransform, typeof(Transform), true);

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
				var world = levelGrid.CellToWorld(cell) + Vector3.up * height + floorOffset;
				Spawn(floorPrefab, world, 0f, root.transform);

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
			+ Vector3.up * height + wallOffset;
		var prefab = wallPrefab;
		if (doorwayPrefab && doorPositions.Any(d => Vector3.Distance(d, world) <= doorDetectionRadius))
			prefab = doorwayPrefab;
		Spawn(prefab, world, baseYaw + wallYawOffset, root);
	}

	private GameObject Spawn(GameObject prefab, Vector3 world, float yaw, Transform root)
	{
		var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
		Undo.RegisterCreatedObjectUndo(instance, "Generate Room");
		SceneManager.MoveGameObjectToScene(instance, root.gameObject.scene);
		instance.transform.SetParent(root, true);
		instance.transform.position = world;
		instance.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
		return instance;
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
