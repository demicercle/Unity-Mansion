using System.Linq;
using UnityEngine;

/// <summary>Contexte d'un picking souris (état lu par le picker à chaque frame).</summary>
public struct PickContext
{
	public Vector2 mousePosition;
	public CharacterEntity selectedCharacter;
	public ItemData itemToUse;
	public float maxNavDistance;
	public int debugMode;
	public Camera cam;
}

/// <summary>
/// Résultat d'un picking souris : ce qui est sous le curseur (None / Navigation / Interaction / Aim),
/// avec les hits bruts et les composants typés (character / prop / attackable).
/// </summary>
public struct MousePick
{
	public const int None = 0;
	public const int Navigation = 1;
	public const int Interaction = 2;
	public const int Aim = 3;

	public int kind;
	public RaycastHit hit; // hit retenu (point snappé sur le navmesh si kind == Navigation)
	public RaycastHit aimHit, interactionHit, navigationHit, wallsHit;
	public bool hitAim, hitInteractions, hitNavigation, hitWalls;
	public CharacterEntity character;
	public PropComponent prop;
	public IAttackable attackable;

	public bool HasHit => kind != None && hit.collider;
}

/// <summary>
/// Fait les raycasts souris (visée / interaction / navigation) UNE fois par frame :
/// le résultat (MousePick) est mis en cache et réutilisé tant que la souris, le perso sélectionné
/// ou l'item à utiliser n'ont pas changé (hover et clic lisent le même pick, plus de double raycast).
/// </summary>
public class MousePicker
{
	public MousePick CurrentPick { get; private set; }

	private bool _hasPick;
	private Vector2 _lastMousePosition;
	private CharacterEntity _lastCharacter;
	private ItemData _lastItem;

	/// <summary>Pick avec cache : réutilise CurrentPick si les entrées n'ont pas changé depuis le dernier Pick.</summary>
	public MousePick Pick(PickContext ctx)
	{
		if (_hasPick && ctx.mousePosition == _lastMousePosition && ctx.selectedCharacter == _lastCharacter && ctx.itemToUse == _lastItem)
			return CurrentPick;
		return PickFresh(ctx);
	}

	/// <summary>Pick toujours frais (force de nouveaux raycasts).</summary>
	public MousePick PickFresh(PickContext ctx)
	{
		CurrentPick = DoPick(ctx);
		_hasPick = true;
		_lastMousePosition = ctx.mousePosition;
		_lastCharacter = ctx.selectedCharacter;
		_lastItem = ctx.itemToUse;
		return CurrentPick;
	}

	private MousePick DoPick(PickContext ctx)
	{
		var pick = new MousePick { kind = MousePick.None, hit = default };

		if (GameTurnManager.Instance.IsLoading())
			return pick;

		var cam = ctx.cam ? ctx.cam : Camera.main;
		if (!cam)
		{
			Debug.LogWarning("MousePicker cannot raycast: no main camera");
			return pick;
		}

		var ray = cam.ScreenPointToRay(ctx.mousePosition);

		if (ctx.selectedCharacter && ctx.selectedCharacter.IsAiming())
		{
			pick.hitAim = Physics.Raycast(ray, out pick.aimHit, 100f, Layers.MaskAiming);
			if (pick.hitAim && RoomTrigger.IsPositionVisible(pick.aimHit.point))
			{
				pick.hit = pick.aimHit;
				pick.kind = MousePick.Aim;
				return pick;
			}
		}

		pick.hitAim = false;

		var raycastLayers = ctx.itemToUse ? Layers.MaskItem(ctx.itemToUse, true, false) : Layers.MaskInteraction;
		pick.hitInteractions = (!ctx.selectedCharacter || !ctx.selectedCharacter.IsAiming())
		                       && Physics.Raycast(ray, out pick.interactionHit, 100f, raycastLayers);

		if (pick.hitInteractions && RoomTrigger.IsPositionVisible(pick.interactionHit.point))
		{
			pick.hit = pick.interactionHit;
			pick.kind = MousePick.Interaction;

			foreach (var cursorHandler in pick.interactionHit.collider.GetComponents<ICursorHandler>()
				         .Concat(pick.interactionHit.collider.GetComponentsInChildren<ICursorHandler>()))
			{
				cursorHandler.CursorOver();
			}

			// composants typés pour les handlers (hover / clic)
			pick.character = pick.hit.collider.GetComponent<CharacterEntity>();
			pick.prop = pick.hit.collider.GetComponent<PropComponent>();
			pick.attackable = pick.hit.collider.GetComponent<IAttackable>();

			return pick;
		}

		raycastLayers = ctx.itemToUse ? Layers.MaskItem(ctx.itemToUse, false, true) : Layers.MaskNavigation;
		pick.hitNavigation = (!ctx.itemToUse || ctx.itemToUse.RaycastNavigation())
		                     && Physics.Raycast(ray, out pick.navigationHit, 100f, raycastLayers);

		if (pick.hitNavigation && RoomTrigger.IsPositionVisible(pick.navigationHit.point))
		{
			if (ctx.itemToUse && !ctx.itemToUse.CanBeUsedAt(pick.navigationHit.point))
				return pick; // kind reste None

			if (NavUtils.TryGetNearestNavPosition(pick.navigationHit.point, ctx.maxNavDistance, out var navPosition))
			{
				pick.hitWalls = Physics.Linecast(navPosition, ray.origin, out pick.wallsHit, Layers.MaskWall);
				if (!pick.hitWalls)
				{
					pick.hit = pick.navigationHit;
					pick.hit.point = navPosition;
					pick.kind = MousePick.Navigation;
					return pick;
				}
				else if (ctx.debugMode > 0)
				{
					DebugDrawer.Line(navPosition, pick.wallsHit.point, Color.red);
					DebugDrawer.Sphere(pick.wallsHit.point, pick.wallsHit.normal, Vector3.one * 0.1f, Color.red);
				}
			}
		}

		return pick;
	}
}
