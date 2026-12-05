using System.Collections;
using UnityEngine;
using EventType = CharacterAnimation.EventType;

/// <summary>État "Talk" : approcher un PNJ et engager la conversation (porté de WaitCharacterTalk). Fire-and-forget.</summary>
public class TalkState : CharacterFSMState
{
	private readonly CharacterEntity npc;

	public TalkState(CharacterEntity npc)
	{
		this.npc = npc;
	}

	public override IEnumerator Run()
	{
		routines.SetDebugString("WaitCharacterTalk " + npc);
		if (CharacterRoutines.debugMode > 0) Debug.Log(">> TalkState: " + routines + " " + npc);

		var talkDistance = self.GetTalkDistance(npc);
		yield return StartRoutine(routines.WaitCharacterMovedToTarget(npc, talkDistance, false)); // wait character talk

		if (!self.GetAgent().ReachedDestination())
		{
			Debug.LogWarning(routines + " talk distance not reached, abort");
			yield break;
		}

		while (!self.IsFacingPosition(npc.GetPosition()))
		{
			self.LookWorldPosition(npc.GetPosition(), Time.deltaTime);
			yield return null;
		}

		while (!npc.IsFacingPosition(self.GetPosition()))
		{
			npc.LookWorldPosition(self.GetPosition(), Time.deltaTime);
			yield return null;
		}

		if (CharacterRoutines.debugMode > 0) Debug.Log(routines + " Use Talk action npc=" + npc);
		self.UseAction(CharacterAction.Talk, true, npc);
	}
}

/// <summary>État "GiveItem" : donner un item à un membre du groupe (porté de WaitCharacterGiveItem).</summary>
public class GiveItemState : CharacterFSMState
{
	private readonly ItemData draggedItem;
	private readonly CharacterEntity partyChar;

	public GiveItemState(ItemData draggedItem, CharacterEntity partyChar)
	{
		this.draggedItem = draggedItem;
		this.partyChar = partyChar;
	}

	public override IEnumerator Run()
	{
		routines.SetDebugString("WaitCharacterGiveItem");
		if (CharacterRoutines.debugMode > 0) Debug.Log(routines + " GiveItemState " + draggedItem + " to " + partyChar);

		self.StopFollow();
		partyChar.StopFollow();

		var reachDistance = partyChar.GetRadius() + self.GetRadius() + CharacterRoutines.MinGiveDistance;

		if (self.GetDistanceTo(partyChar.GetPosition()) > reachDistance)
		{
			yield return StartRoutine(routines.WaitCharacterMovedToTarget(partyChar, reachDistance, false));
		}

		if (self.GetDistanceTo(partyChar.GetPosition()) <= reachDistance)
		{
			if (CharacterRoutines.debugMode > 0) Debug.Log(routines + " GiveItemState reachDistance=" + reachDistance);

			while (!self.IsFacingPosition(partyChar.GetPosition()))
			{
				self.LookWorldPosition(partyChar.GetPosition(), Time.deltaTime);
				yield return null;
			}

			self.TryGetComponent(out Inventory selfInventory);
			partyChar.TryGetComponent(out Inventory partyInventory);
			if (selfInventory && partyInventory)
			{
				if (!selfInventory.TryTransfertItemTo(draggedItem, partyInventory))
				{
					if (CharacterRoutines.debugMode > 0) Debug.Log(routines + " GiveItemState FloatingText_Cant");
					self.FloatingText_Cant();
				}
				else
				{
					if (CharacterRoutines.debugMode > 0) Debug.Log(routines + " GiveItemState NotifyTransfered");
					Inventory.NotifyTransfered(selfInventory, partyInventory, draggedItem);

					self.UseAction(CharacterAction.GiveItem, true, partyChar);

					if (self.TryGetAnimation(out var anim))
						yield return anim.WaitEvents(EventType.Hit, EventType.Shoot);
				}
			}
		}
	}
}

/// <summary>État "DropItem" : lâcher un item au sol (loot bag) (porté de WaitCharacterDropItem).</summary>
public class DropItemState : CharacterFSMState
{
	private readonly ItemData draggedItem;
	private readonly Vector3 worldPosition;

	public DropItemState(ItemData draggedItem, Vector3 worldPosition)
	{
		this.draggedItem = draggedItem;
		this.worldPosition = worldPosition;
	}

	public override IEnumerator Run()
	{
		routines.SetDebugString("WaitCharacterDropItem");
		if (CharacterRoutines.debugMode > 0) Debug.Log(routines + " DropItemState " + draggedItem + " to " + worldPosition);

		self.StopFollow();

		var reachDistance = self.GetRadius() + CharacterRoutines.MinGiveDistance;
		if (self.GetDistanceTo(worldPosition) > reachDistance)
		{
			yield return StartRoutine(routines.WaitCharacterMoved(worldPosition, reachDistance, false, false)); // drop item
		}

		if (self.GetDistanceTo(worldPosition) <= reachDistance)
		{
			self.TryGetComponent(out Inventory selfInventory);

			if (selfInventory)
			{
				if (!selfInventory.TryCreateLootBag(draggedItem, worldPosition, out var lootBag))
				{
					self.FloatingText_Cant();
				}
				else
				{
					Inventory.NotifyTransfered(selfInventory, lootBag, draggedItem);

					self.UseAction(CharacterAction.DropItem, true, draggedItem);

					if (self.TryGetAnimation(out var anim))
						yield return anim.WaitEvents(EventType.Hit, EventType.Shoot);
				}
			}
		}
	}
}

/// <summary>État "Reload" : recharger une arme avec des munitions (porté de WaitCharacterReloadWeapon).</summary>
public class ReloadState : CharacterFSMState
{
	private readonly WeaponData weapon;
	private readonly ItemData ammoItem;

	public ReloadState(WeaponData weapon, ItemData ammoItem)
	{
		this.weapon = weapon;
		this.ammoItem = ammoItem;
	}

	public override IEnumerator Run()
	{
		routines.SetDebugString("WaitCharacterReloadWeapon");
		if (CharacterRoutines.debugMode > 0) Debug.Log(routines + " ReloadState " + weapon + " ammo=" + ammoItem);

		if (!self.TryGetComponent(out Inventory selfInventory))
		{
			Debug.LogWarning(routines + " has no inventory to reload weapon");
			yield break;
		}

		if (!weapon.CanBeReloadedWithAmmo(ammoItem))
		{
			self.FloatingText_Cant(); // wrong ammo
			yield break;
		}

		if (!self.HasActions())
		{
			self.FloatingText_Cant(); // no action to reload
			yield break;
		}

		self.SetAiming(false);
		self.SetCurrentWeapon(weapon);
		self.TryGetAnimation(out var anim);

		if (anim)
		{
			anim.SwitchWeapons(true);
			do yield return null;
			while (anim.IsSwitchingWeapons);
		}

		if (weapon.IsFullAmmo())
		{
			self.FloatingText(LanguageSettings.Main.Full);
			yield break;
		}

		self.UseAction(CharacterAction.Reload, true, weapon);

		while (ammoItem.GetQuantity() > 0 && !weapon.IsFullAmmo())
		{
			ammoItem.AddQuantity(-1);
			weapon.AddAmmo(1);
			yield return null;
		}

		if (ammoItem.GetQuantity() <= 0)
		{
			if (!selfInventory.TryRemoveItem(ammoItem))
			{
				Debug.LogWarning(routines + " unable to remove item " + ammoItem);
			}
		}

		self.FloatingText(LanguageSettings.Main.Reload);

		selfInventory.NotifyChanged();

		if (anim)
		{
			yield return new WaitForSeconds(anim.GetReloadAnimDuration());
		}
		else
		{
			yield return new WaitForSeconds(CharacterRoutines.DefaultWaitSeconds);
		}
	}
}
