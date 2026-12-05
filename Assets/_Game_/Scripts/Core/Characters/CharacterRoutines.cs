using System;
using UnityEngine;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine.UI;
using EventType = CharacterAnimation.EventType;

public class CharacterRoutines : MonoBehaviour
{
	internal const float SearchPathTimeout = 8.0f;
	internal const float DefaultWaitSeconds = 1.0f;
	internal const float MinDeltaToMove = 0.01f;
	internal const float MinGiveDistance = 0.15f;
	internal const float PatrolSpeedScale = 0.45f;
	
	public static int debugMode { get; set; }
	public static List<CharacterRoutines> activeInstances = new List<CharacterRoutines>();
	
	
	
	public static bool AnyActiveRoutines() => activeInstances.Count > 0;
	
	public static CharacterRoutines[]  GetActiveRoutines() => activeInstances.ToArray();
	
	public static Coroutine DoLookPositionOn(CharacterEntity character, Vector3 lookPosition)
	{
		return character.StartCoroutine(character.Routines.WaitCharacterLookPosition(lookPosition));
	}

	public System.Action onStarted, onStopped;

	private object assignedTarget;
	
	public float LastTimeAssignedTarget { get; private set; }

	public bool HasAssignedTarget() => assignedTarget != null;
	
	public bool AnyActive()
	{
		return activeInstances.Contains(this);
	}
	
	public void AssignMoveAndAttack(IAttackable target, bool losCheck, bool useAction)
	{
		LastTimeAssignedTarget = Time.time;
		assignedTarget = target;
		if(debugMode > 0) Debug.Log(this + " AssignAttack " + target + " useAction=" + useAction  + " losCheck=" + losCheck + " time=" + LastTimeAssignedTarget);
		fsm.Assign(new MoveAndAttackCommand(target, losCheck, !_selfCharacter.InParty()));
	}

	public void AssignShootAt(Vector3 position, bool useAction = true)
	{
		if(debugMode > 0) Debug.Log(this + " AssignShootAt " + position);
		fsm.Assign(new ShootAtCommand(position, useAction));
	}
	
	public void AssignPerformAttack(IAttackable target, bool useAction = true)
	{
		LastTimeAssignedTarget = Time.time;
		assignedTarget = target;
		if(debugMode > 0) Debug.Log(this + " AssignAttackInstant " + target + " useAction=" + useAction);
		fsm.Assign(new PerformAttackCommand(target, useAction));
		//OnAssignAction?.Invoke();
	}
	
	public void AssignInteract(PropComponent clickedProp) 
	{
		LastTimeAssignedTarget = Time.time;
		assignedTarget = clickedProp;
		if(debugMode > 0) Debug.Log(this + " AssignInteract " + clickedProp);
		fsm.Assign(new InteractCommand(clickedProp));
	}
	public void AssignInteractAtWaypoint(PropComponent clickedProp, Waypoint waypoint)
	{
		LastTimeAssignedTarget = Time.time;
		assignedTarget = clickedProp;
		if(debugMode > 0) Debug.Log(this + " AssignInteractAtWaypoint " + clickedProp + " " + waypoint);
		fsm.Assign(new InteractAtWaypointCommand(clickedProp, waypoint));
	}
	public void AssignMoveToDestination(Vector3 navPosition, float reachDistance, bool raycastForDestructible = false)
	{
		LastTimeAssignedTarget = Time.time;
		assignedTarget = null;
		if(debugMode > 0) Debug.Log(this + " AssignMoveToDestination " + navPosition);
		fsm.Assign(new MoveToDestinationCommand(navPosition, reachDistance, raycastForDestructible)); // assign move to destination
	}
	public void AssignMoveToWaypoint(Waypoint waypoint, System.Action onComplete = null)
	{
		LastTimeAssignedTarget = Time.time;
		assignedTarget = waypoint;
		if(debugMode > 0) Debug.Log(this + " AssignMoveToWaypoint " + waypoint );
		fsm.Assign(new MoveToWaypointCommand(waypoint, onComplete));
	}
	public void AssignUseAction(CharacterAction waitAction)
	{
		LastTimeAssignedTarget = Time.time;
		assignedTarget = null;
		if(debugMode > 0) Debug.Log(this + " AssignWaitAction " + waitAction);
		fsm.Assign(new UseActionCommand(waitAction));
	}
	public void AssignLookPosition(Vector3 lookPosition)
	{
		LastTimeAssignedTarget = Time.time;
		assignedTarget = null;
		if(debugMode > 0) Debug.Log(this + " AssignLookPosition ");
		if (debugMode > 0) DebugDrawer.Line(_selfCharacter.GetEyesPosition(), lookPosition, Color.magenta, 1.0f);//TODO defaultDrawDuration
		fsm.Assign(new LookCommand(lookPosition));
	}
	public void AssignTalk(CharacterEntity npc) // TODO all " Assign " methods should return the coroutine
	{
		LastTimeAssignedTarget = Time.time;
		assignedTarget = npc;
		if(debugMode > 0) Debug.Log(this + " AssignTalk " + npc);
		fsm.Assign(new TalkCommand(npc));
	}
	public void AssignUseItemOn(ItemData itemToUse, object objectTo)
	{
		LastTimeAssignedTarget = Time.time;
		assignedTarget = objectTo;
		if(debugMode > 0) Debug.Log(this + " AssignUseItem " + itemToUse + " on " + objectTo);
		fsm.Assign(new UseItemOnCommand(itemToUse, objectTo));
	}

	public void AssignUseItemAt(ItemData itemToUse, Vector3 position)
	{
		LastTimeAssignedTarget = Time.time;
		assignedTarget = null;
		if(debugMode > 0) Debug.Log(this + " AssignUseItem " + itemToUse + " at " + position);
		fsm.Assign(new UseItemAtCommand(itemToUse, position));
	}


	public void AssignGiveItem(ItemData draggedItem, CharacterEntity partyChar)
	{
		LastTimeAssignedTarget = Time.time;
		assignedTarget = partyChar;
		if(debugMode > 0) Debug.Log(this + " AssignGiveItem " + draggedItem + " " + partyChar);
		fsm.Assign(new GiveItemCommand(draggedItem, partyChar));
	}
	
	public void AssignDropItem(ItemData draggedItem,  Vector3 worldPosition)
	{
		LastTimeAssignedTarget = Time.time;
		assignedTarget = null;
		if(debugMode > 0) Debug.Log(this + " AssignDropItem " + draggedItem + " " + worldPosition);
		fsm.Assign(new DropItemCommand(draggedItem, worldPosition));
	}
	
	// leader assign
	public void Leader_AssignMoveToDestination(Vector3 navPosition)
	{
		if(debugMode > 0) Debug.Log(this + " Leader_AssignMoveToDestination ");
		_selfCharacter.Routines.AssignMoveToDestination(navPosition, _selfCharacter.GetAgent().GetMinReachDistance(), false);
		Leader_AssignFollows();
	}
	public void Leader_AssignInteract(PropComponent clickedProp)
	{
		if(debugMode > 0) Debug.Log(this + " Leader_AssignInteract ");
		_selfCharacter.Routines.AssignInteract(clickedProp);
		Leader_AssignFollows();
	}
	public void Leader_AssignAttack(IAttackable other)
	{
		if(debugMode > 0) Debug.Log(this + " Leader_AssignAttack ");
		_selfCharacter.Routines.AssignMoveAndAttack(other, true, GameTurnManager.Instance.IsTurnBasedMode());
		Leader_AssignFollows();
	}
	public void Leader_AssignTalk(CharacterEntity npc)
	{
		if(debugMode > 0) Debug.Log(this + " Leader_AssignTalk ");
		_selfCharacter.Routines.AssignTalk(npc);
		Leader_AssignFollows();
	}
	
	private void AssignFollows(CharacterEntity leader)
	{
		if(debugMode > 0) Debug.Log(this + " AssignFollows " + leader);
		StopAllRoutines();

		_selfCharacter.GetAgent().SetFollowLeader(leader);
	}

	private void Leader_AssignFollows()
	{
		var leader = default(CharacterEntity);
		
		foreach (var partyCharacter in CharacterEntity.GetPartyCharacters())
		{
			if (partyCharacter == _selfCharacter)
			{
				leader = partyCharacter;
				break;
			}
		}
		
		if (!leader)
		{
			Debug.LogWarning(this + " can't Leader_AssignFollows");
			return;
		}

		foreach (var partyCharacter in CharacterEntity.GetPartyCharacters().OrderBy(c => Vector3.Distance(leader.GetPosition(), c.GetPosition())))
		{
			if (partyCharacter != _selfCharacter)
			{
				partyCharacter.Routines.AssignFollows(leader);
				leader = partyCharacter;
			}
		}
	}
	
	public void StopAllRoutines()
	{
		if (fsm) fsm.StopAll();
	}
	
#region PRIVATE

	internal void NotifyStarted() => onStarted?.Invoke();
	internal void NotifyStopped() => onStopped?.Invoke();
	internal void SetDebugString(string newDebugString) => debugString = newDebugString;

	private CharacterEntity _selfCharacter;
	private CharacterStateMachine fsm;

	internal CharacterEntity Self => _selfCharacter;
	internal CharacterStateMachine Fsm => fsm;

	private void OnEnable()
	{
		_selfCharacter = GetComponent<CharacterEntity>();
		if(!_selfCharacter) Debug.LogError(this + " absolutely needs a character!");
		fsm = GetComponent<CharacterStateMachine>();
		if(!fsm) fsm = gameObject.AddComponent<CharacterStateMachine>();
	}

	private void OnDisable()
	{
		StopAllRoutines();
	}
	
	internal IEnumerator WaitCharacterInteract(PropComponent clickedProp)
	{
		var state = new InteractState(clickedProp, null);
		state.Enter(fsm);
		return state.Run();
	}

	internal IEnumerator WaitCharacterAttack(IAttackable target, bool losCheck, bool raycastForDestructible)
	{
		var state = new MoveAttackState(target, losCheck, raycastForDestructible);
		state.Enter(fsm);
		return state.Run();
	}


	internal bool LOSCheck(IAttackable target)
	{
		if (!_selfCharacter.LOSCheck(target))
		{
			if (debugMode > 0) Debug.Log(_selfCharacter + " los obstructed, try to find better position");
			_selfCharacter.FloatingText_Cant();
			return false;
		}

		return true;
	}

	internal IEnumerator WaitCharacterShootAt(Vector3 worldPosition, bool useAction)
	{
		var state = new ShootState(worldPosition, useAction);
		state.Enter(fsm);
		return state.Run();
	}

	internal IEnumerator WaitCharacterPerformAttack(IAttackable target, bool useAction)
	{
		var state = new AttackState(target, useAction);
		state.Enter(fsm);
		return state.Run();
	}

	internal IEnumerator YieldWeaponSwitch()
	{
		if (_selfCharacter.TryGetAnimation(out var anim))
		{
			if (!anim.WeaponsSwitched())
			{
				if(debugMode > 0) Debug.Log(this + " YieldWeaponSwitch");
				anim.SwitchWeapons(true);

				do yield return null;
				while (anim.IsSwitchingWeapons);
			}
		}
	}
	
	internal IEnumerator ProcessLastShootResults(int atkRoll, IAttackable forceHitTarget = null)
	{
		if(debugMode > 0) Debug.Log(this + " ProcessLastShootResults atkRoll=" + atkRoll + " forceHitTarget=" + forceHitTarget);
		
		var ignoredColliders = new List<Collider>();
		var weapon = _selfCharacter.GetCurrentWeapon();
		var shootIndex = 0;
		var fromPosition = _selfCharacter.GetShootFromPosition();
		if (_selfCharacter.GetLastShootHits(out var shoots))
		{
			foreach (var shootHit in shoots)
			{
				if(debugMode > 0) Debug.Log(this + " " + shootIndex + " shootHit=" + shootHit.collider);

				var delay = weapon.GetShootDelay(shootIndex);
				
				if (delay > 0) 
					yield return new WaitForSeconds(delay);
				else 
					yield return null;
				
				shootIndex++;

				if (_selfCharacter.TryGetAnimation(out var anim))
				{
					foreach (var wp in anim.GetWeaponRenderers())
					{
						wp.OnShoot(fromPosition, shootHit.point);
					}
				}
				
				if (shootHit.collider)
				{
					if (!weapon.AllowMultipleHit() && ignoredColliders.Contains(shootHit.collider)) 
						continue; // to prevent hitting twice the same target
					
					ignoredColliders.Add(shootHit.collider);
					
					if (shootHit.collider.TryGetComponent(out IAttackable target))
					{
						ProcessHit(target, atkRoll);
						
						if (target == forceHitTarget)
							forceHitTarget = null;
						
						continue;
					}
				}
				
				weapon.TrySpawnDecal(shootHit);
			}
		}
		
		if(forceHitTarget != null)
			ProcessHit(forceHitTarget, atkRoll);

		yield return new WaitForSeconds(DefaultWaitSeconds);
	}

	internal void ProcessHit(IAttackable target, int atkRoll)
	{
		if (atkRoll < 0f)
			atkRoll = target is CharacterEntity ? _selfCharacter.RollDice() : DicePool.RollDice();
		
		if (debugMode > 0) Debug.Log(this + " ProcessHit " + " atkRoll=" + atkRoll + " target=" + target);
		
		var atkResult = _selfCharacter.TryHit(target, atkRoll);
		switch (atkResult)
		{
			case CharacterEntity.AttackResult.Miss:
				Debug.Log(this + " AttackResult.Miss " + target);
				//GameCanvas.Instance.FloatingText(_selfCharacter, LanguageSettings.GetSettings(DialogFiles.main).GetLine(10, "miss!"));
				break;
			
			case CharacterEntity.AttackResult.Dodge:
				Debug.Log(this + " AttackResult.Dodge by " + target);
				//GameCanvas.Instance.FloatingText(target, LanguageSettings.GetSettings(DialogFiles.main).GetLine(11, "dodge!"));
				break;
			
			case CharacterEntity.AttackResult.Hit:
				var damageInfo = new DamageInfo()
				{
					amount = _selfCharacter.GetLastAttackDamage(atkRoll),
					isRanged = _selfCharacter.IsUsingRangeWeapon()
				};
				Debug.Log(this + " AttackResult.Hit " + target + " " + damageInfo);
				target.TakeDamage(damageInfo, _selfCharacter);
				break;
		}

		if (target is CharacterEntity)
		{
			var defender = target as CharacterEntity;
			
			if (!defender.IsDead() && defender.TryGetComponent(out CharacterDetection detection))
			{
				detection.SetCharacterDetected(_selfCharacter, true); // warn target if attack missed
			}

			defender.TryRiposte(_selfCharacter);
		}
	}

	internal IEnumerator WaitCharacterLookPosition(Vector3 pos) => WaitCharacterLookDirection(pos - _selfCharacter.GetPosition());
	
	internal IEnumerator WaitCharacterLookDirection(Vector3 dir)
	{
		debugString = "WaitCharacterLookDirection";
		_selfCharacter.StopAgent();
		
		while (!_selfCharacter.IsFacingDirection(dir))
		{
			_selfCharacter.LookDirection(dir, Time.deltaTime);
			yield return null;
		}
	}
	
	internal IEnumerator WaitMoveCharacterToWaypoint(Waypoint waypoint, System.Action onComplete = null)
	{
		debugString = "WaitMoveCharacterToWaypoint";
		if(debugMode > 0) Debug.Log(this + " WaitMoveCharacterToWaypoint " + waypoint);
		
		yield return StartCoroutine(WaitCharacterMoved(waypoint.GetPosition(), waypoint.radius, false, false));
		
		if (_selfCharacter.WaypointReached(waypoint))
		{
			if(!waypoint.ignoreRotation)
				yield return StartCoroutine(WaitCharacterLookDirection(waypoint.GetDirection()));
		}
		
		onComplete?.Invoke();
	}

	internal IEnumerator WaitCharacterRaycastForDestructible()
	{
		var agent = _selfCharacter.GetAgent();
		
		if (_selfCharacter.RaycastForDestructible(out var destructible))
		{
			if (debugMode > 0) Debug.Log(this + " WaitCharacterMovedToTarget RaycastForDestructible " + destructible);
			
			agent.StopMovement();

			if (_selfCharacter.HasActions())
			{
				if (_selfCharacter.CanOpenDoors() && destructible.TryGetComponent(out PropComponent propDoor) && propDoor.IsDoor())
				{
					yield return StartCoroutine(WaitCharacterInteract(propDoor));
				}
				else
				{
					yield return StartCoroutine(WaitCharacterPerformAttack(destructible, true));
				}
			}
			else
			{
				_selfCharacter.FloatingText_Cant();
				yield return new WaitForSeconds(DefaultWaitSeconds);
			}
		}
	}

	internal IEnumerator WaitCharacterMoved(Vector3 dest, float reachDistance, bool raycastForDestructible, bool losCheck, IAttackable target = null)
	{
		var state = new MoveState(dest, reachDistance, raycastForDestructible, losCheck, target);
		state.Enter(fsm);
		return state.Run();
	}
	
	internal IEnumerator WaitCharacterMovedToTarget(object target, float reachDistance, bool raycastForDestructible)
	{
		debugString = "WaitCharacterMovedToTarget " + target + " " + reachDistance.ToString("N2");
		if(debugMode > 0) Debug.Log("WaitCharacterMovedToTarget " + target + " " + reachDistance.ToString("N2"));
		
		var agent = _selfCharacter.GetAgent();
		agent.StopMovement(); // stop any movement
		if (target is CharacterEntity)
		{
			agent.AssignCharacterDestination(target as CharacterEntity, reachDistance);
		}
		else if (target is Waypoint)
		{
			agent.AssignWaypointDestination(target as Waypoint, reachDistance);
		}
		else  if (target is Component)
		{
			agent.AssignTargetDestination((target as Component).transform, reachDistance);
		}
		else
		{
			Debug.LogWarning(this + " invalid target !!! " + target);
			yield break;
		}
			
		if(debugMode > 0) Debug.Log(this + " WaitCharacterMovedToTarget agent.StartMove and SetReachDistance=" + reachDistance);
		agent.SetReachDistance(reachDistance);
		agent.StartMove();
		
		var startTime = Time.time;
		while (agent.GetTargetDestination(out var dest) && !agent.ReachedDestination(dest, reachDistance))
		{
			debugTimeout = (Time.time - startTime);

			if (debugTimeout < 0.01f && !agent.IsMoving())
			{
				if(debugMode > 0) Debug.Log(this + " WaitCharacterMovedToTarget force start move");
				agent.StartMove();
			}

			while (_selfCharacter.TryGetAnimation(out var anim) && anim.IsSwitchingWeapons)
			{
				if(debugMode > 1) Debug.Log(this + " WaitCharacterMovedToTarget wait switch weapons");
				do yield return null;
				while (anim.IsSwitchingWeapons);
			}
			
			if (Time.time - startTime > SearchPathTimeout)
			{
				Debug.LogWarning(this + " WaitCharacterMovedToTarget TIMED_OUT!");
				_selfCharacter.FloatingText_Cant();
				_selfCharacter.StopAgent();
				yield break;
			}

			if (!_selfCharacter.IsMoving())
			{
				if(debugMode > 0) Debug.Log(this + " WaitCharacterMovedToTarget something stopped movement");
				yield break;
			}
			
			if (!_selfCharacter.HasMovePoints())
			{
				if(debugMode > 0) Debug.Log(this + " WaitCharacterMovedToTarget !HasMovePoints");
				if(_selfCharacter.IsControllableByPlayer()) _selfCharacter.FloatingText_Cant();
				agent.StopMovement();
				yield break;
			}

			if (raycastForDestructible)
			{
				yield return StartCoroutine(WaitCharacterRaycastForDestructible());
			}

			var oldPosition = _selfCharacter.GetPosition();

			if(debugMode > 0) DebugDrawer.Path(agent.GetCurrentPath(), false, Color.cyan);
			if(debugMode > 0) DebugDrawer.WireDisc(dest, reachDistance, Color.cyan, 0f);
			
			yield return null;

			var newPosition = _selfCharacter.GetPosition();
			var deltaPos = (newPosition - oldPosition).magnitude; // TODO: use length squared and recalculate move points
			if(debugMode > 1) Debug.Log(this + " WaitCharacterMovedToTarget moving " + deltaPos);
			if (deltaPos >= MinDeltaToMove) // character has moved
			{
				//agent.DropOnGround(); // to avoid overlapping obstacles
				startTime = Time.time; // reset timeout
			}

			if (GameTurnManager.Instance.IsTurnBasedMode())
				_selfCharacter.ConsumeMovePoints(deltaPos, true);
			else
				_selfCharacter.ConsumeMovePoints(0, true);
		}
		
		if(debugMode > 0) Debug.Log(this + " WaitCharacterMovedToTarget reached destination");
		agent.StopMovement();
	}
	
	internal IEnumerator WaitAction(CharacterAction action)
	{
		debugString = "WaitAction " + action;
		if(debugMode > 0) Debug.Log(">> WaitAction: " + this + " " + action);
		yield return new WaitForSeconds(DefaultWaitSeconds*0.25f);
		_selfCharacter.UseAction(action, true, null);
		yield return new WaitForSeconds(DefaultWaitSeconds*0.75f);
	}

	internal IEnumerator WaitCharacterTalk(CharacterEntity npc)
	{
		debugString = "WaitCharacterTalk " + npc;
		if(debugMode > 0) Debug.Log(">> WaitCharacterTalk: " + this + " " + npc);

		var talkDistance = _selfCharacter.GetTalkDistance(npc);
		yield return StartCoroutine(WaitCharacterMovedToTarget(npc,talkDistance,false)); // wait character talk

		if (!_selfCharacter.GetAgent().ReachedDestination())
		{
			Debug.LogWarning(this + " talk distance not reached, abort");
			yield break;
		}

		while (!_selfCharacter.IsFacingPosition(npc.GetPosition()))
		{
			_selfCharacter.LookWorldPosition(npc.GetPosition(), Time.deltaTime);
			yield return null;
		}

		while (!npc.IsFacingPosition(_selfCharacter.GetPosition()))
		{
			npc.LookWorldPosition(_selfCharacter.GetPosition(), Time.deltaTime);
			yield return null;
		}

		if(debugMode > 0) Debug.Log(this + " Use Talk action npc=" + npc);
		_selfCharacter.UseAction(CharacterAction.Talk, true, npc);
	}

	internal IEnumerator WaitCharacterUseItemOn( ItemData itemToUse, object objectTo)
	{
		var state = new UseItemState(itemToUse, objectTo);
		state.Enter(fsm);
		return state.Run();
	}

	internal IEnumerator WaitCharacterUseItemAt(ItemData itemToUse, Vector3 position)
	{
		var state = new UseItemState(itemToUse, position);
		state.Enter(fsm);
		return state.Run();
	}

	internal IEnumerator WaitCharacterGiveItem(ItemData draggedItem, CharacterEntity partyChar)
	{
		debugString = "WaitCharacterGiveItem";
		if(debugMode > 0) Debug.Log(this + " WaitCharacterGiveItem " + draggedItem + " to " + partyChar);

		_selfCharacter.StopFollow();
		partyChar.StopFollow();

		var reachDistance = partyChar.GetRadius() + _selfCharacter.GetRadius() + MinGiveDistance;
		
		if (_selfCharacter.GetDistanceTo(partyChar.GetPosition()) > reachDistance)
		{
			yield return StartCoroutine(WaitCharacterMovedToTarget(partyChar, reachDistance, false));
		}

		if (_selfCharacter.GetDistanceTo(partyChar.GetPosition()) <= reachDistance)
		{
			if(debugMode > 0) Debug.Log(this + " WaitCharacterGiveItem reachDistance=" + reachDistance);
			
			while (!_selfCharacter.IsFacingPosition(partyChar.GetPosition()))
			{
				_selfCharacter.LookWorldPosition(partyChar.GetPosition(), Time.deltaTime);
				yield return null;
			}
			
			_selfCharacter.TryGetComponent(out Inventory selfInventory);
			partyChar.TryGetComponent(out Inventory partyInventory);
			if (selfInventory && partyInventory)
			{
				if (!selfInventory.TryTransfertItemTo(draggedItem, partyInventory))
				{
					if(debugMode > 0) Debug.Log(this + " WaitCharacterGiveItem FloatingText_Cant");
					_selfCharacter.FloatingText_Cant();
				}
				else
				{
					if(debugMode > 0) Debug.Log(this + " WaitCharacterGiveItem NotifyTransfered");
					Inventory.NotifyTransfered(selfInventory, partyInventory, draggedItem);
					
					_selfCharacter.UseAction(CharacterAction.GiveItem, true, partyChar);
					
					if (_selfCharacter.TryGetAnimation(out var anim))
						yield return anim.WaitEvents(EventType.Hit, EventType.Shoot);
				}
			}
		}
	}
	
	internal IEnumerator WaitCharacterDropItem(ItemData draggedItem, Vector3 worldPosition)
	{
		debugString = "WaitCharacterDropItem";
		if(debugMode > 0) Debug.Log(this + " WaitCharacterDropItem " + draggedItem + " to " + worldPosition);

		_selfCharacter.StopFollow();
		
		var reachDistance =_selfCharacter.GetRadius() + MinGiveDistance;
		if (_selfCharacter.GetDistanceTo(worldPosition) > reachDistance)
		{
			yield return StartCoroutine(WaitCharacterMoved(worldPosition, reachDistance, false, false)); // drop item
		}

		if (_selfCharacter.GetDistanceTo(worldPosition) <= reachDistance)
		{
			_selfCharacter.TryGetComponent(out Inventory selfInventory);
			
			if (selfInventory)
			{
				if (!selfInventory.TryCreateLootBag(draggedItem, worldPosition, out var lootBag))
				{
					_selfCharacter.FloatingText_Cant();
				}
				else
				{
					Inventory.NotifyTransfered(selfInventory, lootBag, draggedItem);
					
					_selfCharacter.UseAction(CharacterAction.DropItem, true, draggedItem);
					
					if (_selfCharacter.TryGetAnimation(out var anim))
						yield return anim.WaitEvents(EventType.Hit, EventType.Shoot);
				}
			}
		}
	}
	
	internal IEnumerator WaitForNavigation()
	{
		do yield return null;
		while (NavmeshRebuilder.IsNavigationDirty());
	}
	#endregion

	internal float debugTimeout = 0;
	private string debugString = "";
	private void OnGUI()
	{
		if (debugMode > 0)
		{
			Utils.DrawWorldGUI(transform.position, activeInstances.IndexOf(this).ToString() + "\n" + Utils.SplitCamelCase(debugString) + "\n" + debugTimeout.ToString("N2"));
		}
	}

	public void AssignReloadWeapon(WeaponData weapon, ItemData ammoItem)
	{
		if(debugMode > 0) Debug.Log(this + " AssignReloadWeapon " + weapon + " ammo=" + ammoItem);
		fsm.Assign(new ReloadCommand(weapon, ammoItem));
	}

	internal IEnumerator WaitCharacterReloadWeapon(WeaponData weapon, ItemData ammoItem)
	{
		debugString = "WaitCharacterReloadWeapon";
		if (debugMode > 0) Debug.Log(this + " WaitCharacterReloadWeapon " + weapon + " ammo=" + ammoItem);

		if (!_selfCharacter.TryGetComponent(out Inventory selfInventory))
		{
			Debug.LogWarning(this + " has no inventory to reload weapon");
			yield break;
		}

		if (!weapon.CanBeReloadedWithAmmo(ammoItem))
		{
			_selfCharacter.FloatingText_Cant(); // wrong ammo
			yield break;
		}

		if (!_selfCharacter.HasActions())
		{
			_selfCharacter.FloatingText_Cant(); // no action to reload
			yield break;
		}
		
		_selfCharacter.SetAiming(false);
		_selfCharacter.SetCurrentWeapon(weapon);
		_selfCharacter.TryGetAnimation(out var anim);
		
		if (anim)
		{
			anim.SwitchWeapons(true);
			do yield return null;
			while (anim.IsSwitchingWeapons);
		}

		if (weapon.IsFullAmmo())
		{
			_selfCharacter.FloatingText(LanguageSettings.Main.Full);
			yield break;
		}
		
		_selfCharacter.UseAction(CharacterAction.Reload, true, weapon);

		while (ammoItem.GetQuantity() > 0 && !weapon.IsFullAmmo())
		{
			ammoItem.AddQuantity(-1);
			weapon.AddAmmo(1);
			yield return null;
		}
		
		if (ammoItem.GetQuantity() <= 0)
		{
			if(!selfInventory.TryRemoveItem(ammoItem))
			{
				Debug.LogWarning(this + " unable to remove item " + ammoItem);
			}
		}
		
		_selfCharacter.FloatingText(LanguageSettings.Main.Reload);

		selfInventory.NotifyChanged();

		if (anim)
		{
			yield return new WaitForSeconds(anim.GetReloadAnimDuration());
		}
		else
		{
			yield return new WaitForSeconds(DefaultWaitSeconds);
		}
	}
}