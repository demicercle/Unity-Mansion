using UnityEngine;

public enum PendingActionType
{
	PerformAttack,
	MoveAndAttack,
	ShootAt,
}

/// <summary>
/// Action de combat (attaque mêlée, attaque à distance, tir) mise en attente dans la pile
/// du GameTurnManager. Le GTM dépile et exécute ces actions une à une (PendingActionsResolver),
/// afin qu'une seule attaque / action soit résolue à la fois.
/// </summary>
public class PendingAction
{
	public CharacterEntity attacker;
	public PendingActionType type;
	public IAttackable target; // attaques (personnage ou destructible)
	public Vector3 position; // ShootAt
	public bool losCheck;
	public bool useAction;

	public static PendingAction PerformAttack(CharacterEntity attacker, IAttackable target, bool useAction)
	{
		return new PendingAction { attacker = attacker, type = PendingActionType.PerformAttack, target = target, useAction = useAction };
	}

	public static PendingAction MoveAndAttack(CharacterEntity attacker, IAttackable target, bool losCheck, bool useAction)
	{
		return new PendingAction { attacker = attacker, type = PendingActionType.MoveAndAttack, target = target, losCheck = losCheck, useAction = useAction };
	}

	public static PendingAction ShootAt(CharacterEntity attacker, Vector3 position, bool useAction)
	{
		return new PendingAction { attacker = attacker, type = PendingActionType.ShootAt, position = position, useAction = useAction };
	}

	/// <summary>Vrai si l'action peut encore être exécutée (attaquant vivant, cible vivante/non détruite).</summary>
	public bool IsValid()
	{
		if (!attacker || attacker.IsDead())
			return false;

		if (type == PendingActionType.ShootAt)
			return true;

		if (target == null)
			return false;

		if (target is UnityEngine.Object unityObj && !unityObj) // cible détruite entre-temps
			return false;

		if (target is CharacterEntity targetCharacter && targetCharacter.IsDead())
			return false;

		return true;
	}

	/// <summary>Assigne la commande correspondante sur la FSM de l'attaquant.</summary>
	public void Execute()
	{
		switch (type)
		{
			case PendingActionType.PerformAttack:
				attacker.Routines.AssignPerformAttack(target, useAction);
				break;
			case PendingActionType.MoveAndAttack:
				attacker.Routines.AssignMoveAndAttack(target, losCheck, useAction);
				break;
			case PendingActionType.ShootAt:
				attacker.Routines.AssignShootAt(position, useAction);
				break;
		}
	}

	public override string ToString() => type + " " + (attacker ? attacker.name : "null") + " -> " + (target != null ? target.ToString() : position.ToString());
}
