using System.Collections;
using UnityEngine;
using EventType = CharacterAnimation.EventType;

/// <summary>
/// État "UseItem" : utiliser un item sur une cible (personnage/prop) ou à une position du monde.
/// Porté de CharacterRoutines.WaitCharacterUseItemOn / WaitCharacterUseItemAt.
/// </summary>
public class UseItemState : CharacterFSMState
{
	private readonly ItemData itemToUse;
	private readonly object objectTo;   // cible (UseItemOn)
	private readonly Vector3 position;  // position monde (UseItemAt), utilisée si objectTo == null

	public UseItemState(ItemData itemToUse, object objectTo)
	{
		this.itemToUse = itemToUse;
		this.objectTo = objectTo;
	}

	public UseItemState(ItemData itemToUse, Vector3 position)
	{
		this.itemToUse = itemToUse;
		this.position = position;
	}

	public override IEnumerator Run()
	{
		if (objectTo != null)
			yield return StartRoutine(UseItemOn(objectTo));
		else
			yield return StartRoutine(UseItemAt(position));
	}

	private IEnumerator UseItemOn(object objectTo)
	{
		if (!self.HasActions())
		{
			self.FloatingText_Cant();
			self.SetItemToUse(null);
			yield break;
		}

		if (itemToUse.TurnBasedOnly() && !GameTurnManager.Instance.IsTurnBasedMode())
		{
			self.FloatingText(LanguageSettings.Main.NotNow);
			self.SetItemToUse(null);
			yield break;
		}

		var useRange = itemToUse.GetUseRange();
		if (objectTo is CharacterEntity)
		{
			var otherCharacter = objectTo as CharacterEntity;
			if (useRange > 0 && NavUtils.NavDistance(self.GetPosition(), otherCharacter.GetPosition()) > useRange)
			{
				if (CharacterRoutines.debugMode > 0) Debug.Log(routines + " UseItemOn move to target");
				yield return StartRoutine(routines.WaitCharacterMovedToTarget(otherCharacter, useRange, false));
			}

			if (useRange <= 0 || NavUtils.NavDistance(self.GetPosition(), otherCharacter.GetPosition()) <= useRange)
			{
				if (CharacterRoutines.debugMode > 0) Debug.Log(routines + " UseItemOn at useRange");
				while (otherCharacter != self && !self.IsFacingPosition(otherCharacter.GetPosition()))
				{
					self.LookWorldPosition(otherCharacter.GetPosition(), Time.deltaTime);
					yield return null;
				}

				if (!self.TryGetComponent(out Inventory inventory))
				{
					Debug.LogWarning(routines + " has no inventory");
					self.SetItemToUse(null);
					yield break;
				}

				self.SetItemToUse(itemToUse);
				self.UseAction(itemToUse.GetCharacterAction(), true, otherCharacter);

				if (self.TryGetAnimation(out CharacterAnimation anim))
				{
					yield return anim.WaitEvents(EventType.Hit, EventType.Shoot);
				}

				itemToUse.UseOn(otherCharacter.gameObject, self.gameObject);
				itemToUse.AddQuantity(-1);

				if (itemToUse.IsEmpty() && !inventory.TryRemoveItem(itemToUse))
				{
					Debug.LogWarning(routines + " item cannot be removed from inventory");
				}

				inventory.NotifyUsed(itemToUse, otherCharacter);
				inventory.NotifyChanged();

				self.SetItemToUse(null);

				if (CharacterRoutines.debugMode > 0) Debug.Log(routines + " UseItemOn NotifyUsed");
			}
		}
	}

	private IEnumerator UseItemAt(Vector3 position)
	{
		if (CharacterRoutines.debugMode > 0) Debug.Log(routines + " WaitCharacterUseItemAt " + itemToUse);
		routines.SetDebugString("WaitCharacterUseItemAt " + itemToUse);

		if (!self.HasActions())
		{
			if (CharacterRoutines.debugMode > 0) Debug.Log(routines + " UseItemAt !HasActions");
			self.FloatingText_Cant();
			self.SetItemToUse(null);
			yield break;
		}

		if (itemToUse.TurnBasedOnly() && !GameTurnManager.Instance.IsTurnBasedMode())
		{
			if (CharacterRoutines.debugMode > 0) Debug.Log(routines + " UseItemAt !IsTurnBasedMode");
			self.FloatingText(LanguageSettings.Main.NotNow);
			self.SetItemToUse(null);
			yield break;
		}

		if (!self.TryGetComponent(out Inventory inventory))
		{
			Debug.LogWarning(self + " has no inventory");
			self.SetItemToUse(null);
			yield break;
		}

		while (!self.IsFacingPosition(position))
		{
			if (CharacterRoutines.debugMode > 1) Debug.Log(routines + " UseItemAt LookWorldPosition");
			self.LookWorldPosition(position, Time.deltaTime);
			yield return null;
		}

		if (self.TryGetAnimation(out CharacterAnimation anim))
		{
			if (CharacterRoutines.debugMode > 0) Debug.Log(routines + " UseItemAt IsSwitchingWeapons");
			do yield return null;
			while (anim.IsSwitchingWeapons);
		}

		self.UseAction(itemToUse.GetCharacterAction(), true, itemToUse);

		if (anim)
		{
			if (CharacterRoutines.debugMode > 0) Debug.Log(routines + " UseItemAt WaitEvents");
			anim.WaitEvents(EventType.Hit, EventType.Shoot);
			do
			{
				self.SetItemToUse(itemToUse);
				yield return null;
			} while (anim.IsWaitingEvents);
			if (CharacterRoutines.debugMode > 0) Debug.Log(routines + " item Shoot or Hit");
		}

		if (CharacterRoutines.debugMode > 0) Debug.Log(routines + " launch projectile");
		itemToUse.LaunchProjectile(self, position);
		itemToUse.AddQuantity(-1);
		if (itemToUse.IsEmpty() && !inventory.TryRemoveItem(itemToUse))
		{
			Debug.LogWarning("item cannot be removed from inventory");
		}

		inventory.NotifyUsed(itemToUse, position);
		inventory.NotifyChanged();

		yield return new WaitForSeconds(CharacterRoutines.DefaultWaitSeconds); // to end anim?
		self.SetItemToUse(null);
	}
}
