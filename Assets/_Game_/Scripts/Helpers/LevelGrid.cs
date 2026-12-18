using System;
using System.Linq;
using Pathfinding;
using UnityEngine;

[RequireComponent(typeof(Grid))]
public class LevelGrid : MonoBehaviour
{
	[SerializeField] private Color cellFillColor;
	[SerializeField] private Color cellLineColor;
	[SerializeField] private Vector2Int extends;
	[SerializeField] private float cellSize = 2.5f;
	[SerializeField] private float nodeSize = .5f;
	[SerializeField] private Vector3 offset = Vector2.one * 2.5f / 2f;

	private Grid grid;

	public float CellSize
	{
		get => cellSize;
		set
		{
			cellSize = Mathf.Max(0.01f, value);
			var unityGrid = GetComponent<Grid>();
			unityGrid.cellSize = new Vector3(cellSize, 0f, cellSize);
			Utils.SetDirty(this, unityGrid);
		}
	}
	public Vector3 Offset => offset;

	public Vector3 CellToWorld(Vector3Int cell) => GetComponent<Grid>().CellToWorld(cell) + offset;

	public Vector3Int WorldToCell(Vector3 world) => GetComponent<Grid>().WorldToCell(world - offset);

	public Vector3 SnapToWorld(Vector3 world) => CellToWorld(WorldToCell(world));

	[ContextMenu("Update AStar")]
	void UpdateAStar()
	{
		var astar = AstarPath.active;
		if (!astar)
		{
			Debug.LogError(this + " AstarPath not found");
			return;
		}
		
		foreach (var graph in astar.graphs)
		{
			if (graph is GridGraph gridGraph)
			{
			//	gridGraph.center = offset;
			var gridDim = new Vector2(extends.x, extends.y) * 2;
			if(nodeSize >0) gridDim *= cellSize / nodeSize;
				gridGraph.SetDimensions((int)gridDim.x , (int)gridDim.y, nodeSize > 0f ?  nodeSize : gridGraph.nodeSize);
				Utils.SetDirty(graph.active);
			}
		}
	}

	[ContextMenu("Update Camera Bounds")]
	void UpdateCameraBounds()
	{
		var cameraPivot = FindObjectsByType<CameraPivot>(FindObjectsInactive.Exclude, FindObjectsSortMode.None).FirstOrDefault();
		if (cameraPivot != null)
		{ 
			cameraPivot.SetWorldBounds(new Bounds(default, new Vector3(extends.x * 2 * cellSize, cameraPivot.GetWorldBounds().size.y, extends.y * 2 * cellSize)));
			Utils.SetDirty(cameraPivot);
		}
	}

	private void OnDrawGizmos()
	{
		if (!enabled) return;
		if (!grid) grid = GetComponent<Grid>();
		grid.cellSize = new Vector3(cellSize,0,cellSize);
		var world = grid.CellToWorld(Vector3Int.zero) + offset;
		Gizmos.color = cellFillColor;
		Gizmos.DrawCube(world, grid.cellSize);
		Gizmos.color = cellLineColor;
		Gizmos.DrawWireCube(world, grid.cellSize);
	}

	private void Awake()
	{
		grid = GetComponent<Grid>();
	}
}