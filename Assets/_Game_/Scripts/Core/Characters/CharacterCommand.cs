using System.Collections;
using UnityEngine;

/// <summary>
/// Base des commandes d'intention exécutées par <see cref="CharacterStateMachine"/>.
/// Étape 1 du refactor de CharacterRoutines : chaque Assign* construit une commande,
/// la FSM l'exécute (en appelant la routine historique équivalente).
/// </summary>
public abstract class CharacterCommand
{
	public string CommandName => GetType().Name;

	/// <summary>
	/// false = "fire and forget" : ne remplace pas la commande en cours et n'est pas trackée,
	/// comme AssignTalk / AssignUseItemOn / AssignUseItemAt avant le refactor.
	/// </summary>
	public virtual bool ReplaceCurrent => true;

	public abstract IEnumerator CreateRoutine(CharacterRoutines routines);

	/// <summary>Crée l'état exécuté par la FSM. Par défaut : LegacyRoutineState (routine historique).</summary>
	public virtual CharacterFSMState CreateState(CharacterStateMachine fsm) =>
		new LegacyRoutineState(CommandName, () => CreateRoutine(fsm.Routines));
}

public class MoveAndAttackCommand : CharacterCommand
{
	public readonly IAttackable target;
	public readonly bool losCheck;
	public readonly bool raycastForDestructible;
	public MoveAndAttackCommand(IAttackable target, bool losCheck, bool raycastForDestructible)
	{
		this.target = target;
		this.losCheck = losCheck;
		this.raycastForDestructible = raycastForDestructible;
	}
	public override IEnumerator CreateRoutine(CharacterRoutines r) => r.WaitCharacterAttack(target, losCheck, raycastForDestructible);
	public override CharacterFSMState CreateState(CharacterStateMachine fsm) => new MoveAttackState(target, losCheck, raycastForDestructible);
}

public class ShootAtCommand : CharacterCommand
{
	public readonly Vector3 position;
	public readonly bool useAction;
	public ShootAtCommand(Vector3 position, bool useAction) { this.position = position; this.useAction = useAction; }
	public override IEnumerator CreateRoutine(CharacterRoutines r) => r.WaitCharacterShootAt(position, useAction);
	public override CharacterFSMState CreateState(CharacterStateMachine fsm) => new ShootState(position, useAction);
}

public class PerformAttackCommand : CharacterCommand
{
	public readonly IAttackable target;
	public readonly bool useAction;
	public PerformAttackCommand(IAttackable target, bool useAction) { this.target = target; this.useAction = useAction; }
	public override IEnumerator CreateRoutine(CharacterRoutines r) => r.WaitCharacterPerformAttack(target, useAction);
	public override CharacterFSMState CreateState(CharacterStateMachine fsm) => new AttackState(target, useAction);
}

public class InteractCommand : CharacterCommand
{
	public readonly PropComponent prop;
	public InteractCommand(PropComponent prop) { this.prop = prop; }
	public override IEnumerator CreateRoutine(CharacterRoutines r) => r.WaitCharacterInteract(prop);
	public override CharacterFSMState CreateState(CharacterStateMachine fsm) => new InteractState(prop, null);
}

public class InteractAtWaypointCommand : CharacterCommand
{
	public readonly PropComponent prop;
	public readonly Waypoint waypoint;
	public InteractAtWaypointCommand(PropComponent prop, Waypoint waypoint) { this.prop = prop; this.waypoint = waypoint; }
	public override IEnumerator CreateRoutine(CharacterRoutines r) { var st = new InteractState(prop, waypoint); st.Enter(r.Fsm); return st.Run(); }
	public override CharacterFSMState CreateState(CharacterStateMachine fsm) => new InteractState(prop, waypoint);
}

public class MoveToDestinationCommand : CharacterCommand
{
	public readonly Vector3 destination;
	public readonly float reachDistance;
	public readonly bool raycastForDestructible;
	public MoveToDestinationCommand(Vector3 destination, float reachDistance, bool raycastForDestructible)
	{
		this.destination = destination;
		this.reachDistance = reachDistance;
		this.raycastForDestructible = raycastForDestructible;
	}
	public override IEnumerator CreateRoutine(CharacterRoutines r) => r.WaitCharacterMoved(destination, reachDistance, raycastForDestructible, false);
	public override CharacterFSMState CreateState(CharacterStateMachine fsm) => new MoveState(destination, reachDistance, raycastForDestructible);
}

public class MoveToWaypointCommand : CharacterCommand
{
	public readonly Waypoint waypoint;
	public readonly System.Action onComplete;
	public MoveToWaypointCommand(Waypoint waypoint, System.Action onComplete) { this.waypoint = waypoint; this.onComplete = onComplete; }
	public override IEnumerator CreateRoutine(CharacterRoutines r) => r.WaitMoveCharacterToWaypoint(waypoint, onComplete);
	public override CharacterFSMState CreateState(CharacterStateMachine fsm) => new MoveToWaypointState(waypoint, onComplete);
}

public class UseActionCommand : CharacterCommand
{
	public readonly CharacterAction action;
	public UseActionCommand(CharacterAction action) { this.action = action; }
	public override IEnumerator CreateRoutine(CharacterRoutines r) => r.WaitAction(action);
	public override CharacterFSMState CreateState(CharacterStateMachine fsm) => new UseActionState(action);
}

public class LookCommand : CharacterCommand
{
	public readonly Vector3 position;
	public LookCommand(Vector3 position) { this.position = position; }
	public override IEnumerator CreateRoutine(CharacterRoutines r) => r.WaitCharacterLookPosition(position);
	public override CharacterFSMState CreateState(CharacterStateMachine fsm) => new LookState(position);
}

public class TalkCommand : CharacterCommand
{
	public readonly CharacterEntity npc;
	public TalkCommand(CharacterEntity npc) { this.npc = npc; }
	public override bool ReplaceCurrent => false;
	public override IEnumerator CreateRoutine(CharacterRoutines r) => r.WaitCharacterTalk(npc);
	public override CharacterFSMState CreateState(CharacterStateMachine fsm) => new TalkState(npc);
}

public class UseItemOnCommand : CharacterCommand
{
	public readonly ItemData item;
	public readonly object target;
	public UseItemOnCommand(ItemData item, object target) { this.item = item; this.target = target; }
	public override bool ReplaceCurrent => false;
	public override IEnumerator CreateRoutine(CharacterRoutines r) => r.WaitCharacterUseItemOn(item, target);
	public override CharacterFSMState CreateState(CharacterStateMachine fsm) => new UseItemState(item, target);
}

public class UseItemAtCommand : CharacterCommand
{
	public readonly ItemData item;
	public readonly Vector3 position;
	public UseItemAtCommand(ItemData item, Vector3 position) { this.item = item; this.position = position; }
	public override bool ReplaceCurrent => false;
	public override IEnumerator CreateRoutine(CharacterRoutines r) => r.WaitCharacterUseItemAt(item, position);
	public override CharacterFSMState CreateState(CharacterStateMachine fsm) => new UseItemState(item, position);
}

public class GiveItemCommand : CharacterCommand
{
	public readonly ItemData item;
	public readonly CharacterEntity target;
	public GiveItemCommand(ItemData item, CharacterEntity target) { this.item = item; this.target = target; }
	public override IEnumerator CreateRoutine(CharacterRoutines r) => r.WaitCharacterGiveItem(item, target);
	public override CharacterFSMState CreateState(CharacterStateMachine fsm) => new GiveItemState(item, target);
}

public class DropItemCommand : CharacterCommand
{
	public readonly ItemData item;
	public readonly Vector3 position;
	public DropItemCommand(ItemData item, Vector3 position) { this.item = item; this.position = position; }
	public override IEnumerator CreateRoutine(CharacterRoutines r) => r.WaitCharacterDropItem(item, position);
	public override CharacterFSMState CreateState(CharacterStateMachine fsm) => new DropItemState(item, position);
}

public class ReloadCommand : CharacterCommand
{
	public readonly WeaponData weapon;
	public readonly ItemData ammo;
	public ReloadCommand(WeaponData weapon, ItemData ammo) { this.weapon = weapon; this.ammo = ammo; }
	public override IEnumerator CreateRoutine(CharacterRoutines r) => r.WaitCharacterReloadWeapon(weapon, ammo);
	public override CharacterFSMState CreateState(CharacterStateMachine fsm) => new ReloadState(weapon, ammo);
}
