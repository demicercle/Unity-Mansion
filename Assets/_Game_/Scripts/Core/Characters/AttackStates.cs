using System.Collections;
using UnityEngine;

/// <summary>
/// État "MoveAttack" : rejoindre la cible puis attaquer (porté de CharacterRoutines.WaitCharacterAttack).
/// </summary>
public class MoveAttackState : CharacterFSMState
{
	private readonly IAttackable target;
	private readonly bool losCheck;
	private readonly bool raycastForDestructible;

	public MoveAttackState(IAttackable target, bool losCheck, bool raycastForDestructible)
	{
		this.target = target;
		this.losCheck = losCheck;
		this.raycastForDestructible = raycastForDestructible;
	}

	public override IEnumerator Run()
	{
		var reachDistance = self.GetAttackReachDistance(target);

		if (CharacterRoutines.debugMode > 0) Debug.Log("MoveAttackState " + self + " " + target + " losCheck=" + losCheck + " reachDistance=" + reachDistance);

		if (self.TryGetAnimation(out var characterAnim))
		{
			characterAnim.SwitchWeapons(true);
			do yield return null;
			while (characterAnim.IsSwitchingWeapons);
		}

		var atAttackRange = self.IsAtAttackRange(target, losCheck);

		if (!atAttackRange)
		{
			if (CharacterRoutines.debugMode > 0) Debug.Log(routines + " starts moving towards target " + target + " ; reachDistance=" + reachDistance);
			if (GameTurnManager.Instance.IsTurnBasedMode())
			{
				yield return StartRoutine(routines.WaitCharacterMoved(target.GetPosition(), reachDistance, raycastForDestructible, losCheck, target));
			}
			else
			{
				yield return StartRoutine(routines.WaitCharacterMovedToTarget(target, reachDistance, raycastForDestructible));
			}

			atAttackRange = self.IsAtAttackRange(target, losCheck);
			if (CharacterRoutines.debugMode > 0) Debug.Log(routines + " ends move, atAttackRange=" + atAttackRange);
		}

		if (atAttackRange)
		{
			self.StopAgent();

			if (losCheck && !routines.LOSCheck(target))
			{
				if (CharacterRoutines.debugMode > 0) Debug.Log(self + " cannot attack " + target);
				yield break;
			}

			if (CharacterRoutines.debugMode > 0) Debug.Log(self + " atAttackRange of " + target);
			yield return StartRoutine(routines.WaitCharacterPerformAttack(target, true));
		}
		else
		{
			if (CharacterRoutines.debugMode > 0) Debug.Log(self + " no at attack range");
		}
	}
}

/// <summary>
/// État "Attack" : attaque au corps à corps / mélée sur une cible en portée (porté de WaitCharacterPerformAttack).
/// </summary>
public class AttackState : CharacterFSMState
{
	private readonly IAttackable target;
	private readonly bool useAction;

	public AttackState(IAttackable target, bool useAction)
	{
		this.target = target;
		this.useAction = useAction;
	}

	public override IEnumerator Run()
	{
		routines.SetDebugString("WaitCharacterPerformAttack");
		if (CharacterRoutines.debugMode > 0) Debug.Log(routines + " WaitCharacterPerformAttack " + target + " useAction=" + useAction);

		yield return null;

		if (useAction && !self.HasActions())
		{
			if (CharacterRoutines.debugMode > 0) Debug.Log(routines + " cannot attack (no actions)");
			self.FloatingText_Cant();
			yield break;
		}

		yield return StartRoutine(routines.YieldWeaponSwitch());

		var targetPos = target.GetPosition();
		while (!self.IsFacingPosition(targetPos))
		{
			self.LookWorldPosition(targetPos, Time.deltaTime);
			yield return null;
		}

		var currentWeapon = self.GetCurrentWeapon();
		if (currentWeapon.IsReloadable() && currentWeapon.IsEmptyAmmo())
		{
			self.FloatingText(LanguageSettings.Main.Empty);
			yield break;
		}

		yield return StartRoutine(routines.YieldWeaponSwitch());

		self.UseAction(CharacterAction.Attack, useAction, target);

		yield return null;

		var atkRoll = target is CharacterEntity ? self.RollDice() : -1;
		yield return self.WaitAnimationEvent(self.IsUsingRangeWeapon() ? CharacterAnimation.EventType.Shoot : CharacterAnimation.EventType.Hit);

		self.SetAimingPosition(self.GetAimingPosition(target));
		yield return new WaitForFixedUpdate();
		yield return StartRoutine(routines.ProcessLastShootResults(atkRoll, target));
		self.SetAiming(false);
		yield return null;

		if (CharacterRoutines.debugMode > 0) Debug.Log(routines + " attack ends");
		yield return StartRoutine(routines.WaitForNavigation());
	}
}

/// <summary>
/// État "Shoot" : tir à distance sur une position du monde (porté de WaitCharacterShootAt).
/// </summary>
public class ShootState : CharacterFSMState
{
	private readonly Vector3 worldPosition;
	private readonly bool useAction;

	public ShootState(Vector3 worldPosition, bool useAction)
	{
		this.worldPosition = worldPosition;
		this.useAction = useAction;
	}

	public override IEnumerator Run()
	{
		routines.SetDebugString("WaitCharacterShootAt");
		if (CharacterRoutines.debugMode > 0) Debug.Log(routines + " WaitCharacterShootAt " + worldPosition);

		self.StopAgent();

		if (useAction && !self.HasActions())
		{
			if (CharacterRoutines.debugMode > 0) Debug.Log(routines + " cannot attack (no actions)");
			self.FloatingText_Cant();
			yield break;
		}

		if (self.TryGetAnimation(out var anim))
		{
			anim.SwitchWeapons(true);
			do yield return null;
			while (anim.IsSwitchingWeapons);
		}

		while (!self.IsFacingPosition(worldPosition))
		{
			self.LookWorldPosition(worldPosition, Time.deltaTime);
			yield return null;
		}

		yield return StartRoutine(routines.YieldWeaponSwitch());

		self.UseAction(CharacterAction.Attack, useAction, null);

		yield return self.WaitAnimationEvent(self.IsUsingRangeWeapon() ? CharacterAnimation.EventType.Shoot : CharacterAnimation.EventType.Hit);

		yield return StartRoutine(routines.ProcessLastShootResults(-1));
	}
}
