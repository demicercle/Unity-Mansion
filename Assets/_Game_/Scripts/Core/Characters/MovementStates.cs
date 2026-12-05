using System.Collections;
using UnityEngine;

/// <summary>
/// État "MoveToTarget" : déplacement vers une cible vivante (perso/waypoint/composant) via AIDestinationSetter.
/// Porté de CharacterRoutines.WaitCharacterMovedToTarget.
/// </summary>
public class MoveToTargetState : CharacterFSMState
{
	private readonly object target;
	private readonly float reachDistance;
	private readonly bool raycastForDestructible;

	public MoveToTargetState(object target, float reachDistance, bool raycastForDestructible)
	{
		this.target = target;
		this.reachDistance = reachDistance;
		this.raycastForDestructible = raycastForDestructible;
	}

	public override IEnumerator Run()
	{
		routines.SetDebugString("WaitCharacterMovedToTarget " + target + " " + reachDistance.ToString("N2"));
		if (CharacterRoutines.debugMode > 0) Debug.Log("MoveToTargetState " + target + " " + reachDistance.ToString("N2"));

		var agent = self.GetAgent();
		agent.StopMovement(); // stop any movement
		if (target is CharacterEntity)
		{
			agent.AssignCharacterDestination(target as CharacterEntity, reachDistance);
		}
		else if (target is Waypoint)
		{
			agent.AssignWaypointDestination(target as Waypoint, reachDistance);
		}
		else if (target is Component)
		{
			agent.AssignTargetDestination((target as Component).transform, reachDistance);
		}
		else
		{
			Debug.LogWarning(routines + " invalid target !!! " + target);
			yield break;
		}

		if (CharacterRoutines.debugMode > 0) Debug.Log(routines + " MoveToTargetState agent.StartMove and SetReachDistance=" + reachDistance);
		agent.SetReachDistance(reachDistance);
		agent.StartMove();

		var startTime = Time.time;
		var lastDestructibleRaycast = -1f; // -1 => premier raycast immédiat
		while (agent.GetTargetDestination(out var dest) && !agent.ReachedDestination(dest, reachDistance))
		{
			routines.debugTimeout = (Time.time - startTime);

			if (routines.debugTimeout < 0.01f && !agent.IsMoving())
			{
				if (CharacterRoutines.debugMode > 0) Debug.Log(routines + " MoveToTargetState force start move");
				agent.StartMove();
			}

			while (self.TryGetAnimation(out var anim) && anim.IsSwitchingWeapons)
			{
				if (CharacterRoutines.debugMode > 1) Debug.Log(routines + " MoveToTargetState wait switch weapons");
				do yield return null;
				while (anim.IsSwitchingWeapons);
			}

			if (Time.time - startTime > CharacterRoutines.SearchPathTimeout)
			{
				Debug.LogWarning(routines + " MoveToTargetState TIMED_OUT!");
				self.FloatingText_Cant();
				self.StopAgent();
				yield break;
			}

			if (!self.IsMoving())
			{
				if (CharacterRoutines.debugMode > 0) Debug.Log(routines + " MoveToTargetState something stopped movement");
				yield break;
			}

			if (!self.HasMovePoints())
			{
				if (CharacterRoutines.debugMode > 0) Debug.Log(routines + " MoveToTargetState !HasMovePoints");
				if (self.IsControllableByPlayer()) self.FloatingText_Cant();
				agent.StopMovement();
				yield break;
			}

			if (raycastForDestructible && Time.time - lastDestructibleRaycast >= CharacterRoutines.DestructibleRaycastInterval)
			{
				lastDestructibleRaycast = Time.time;
				yield return StartRoutine(routines.WaitCharacterRaycastForDestructible());
			}

			var oldPosition = self.GetPosition();

			if (CharacterRoutines.debugMode > 0) DebugDrawer.Path(agent.GetCurrentPath(), false, Color.cyan);
			if (CharacterRoutines.debugMode > 0) DebugDrawer.WireDisc(dest, reachDistance, Color.cyan, 0f);

			yield return null;

			var newPosition = self.GetPosition();
			var deltaPos = (newPosition - oldPosition).magnitude; // TODO: use length squared and recalculate move points
			if (CharacterRoutines.debugMode > 1) Debug.Log(routines + " MoveToTargetState moving " + deltaPos);
			if (deltaPos >= CharacterRoutines.MinDeltaToMove) // character has moved
			{
				startTime = Time.time; // reset timeout
			}

			TurnRules.ConsumeMovement(self, deltaPos);
		}

		if (CharacterRoutines.debugMode > 0) Debug.Log(routines + " MoveToTargetState reached destination");
		agent.StopMovement();
	}
}

/// <summary>
/// État "MoveToWaypoint" : déplacement vers un Waypoint (+ rotation optionnelle), avec callback onComplete.
/// Porté de CharacterRoutines.WaitMoveCharacterToWaypoint.
/// </summary>
public class MoveToWaypointState : CharacterFSMState
{
	private readonly Waypoint waypoint;
	private readonly System.Action onComplete;

	public MoveToWaypointState(Waypoint waypoint, System.Action onComplete = null)
	{
		this.waypoint = waypoint;
		this.onComplete = onComplete;
	}

	public override IEnumerator Run()
	{
		routines.SetDebugString("WaitMoveCharacterToWaypoint");
		if (CharacterRoutines.debugMode > 0) Debug.Log(routines + " WaitMoveCharacterToWaypoint " + waypoint);

		yield return StartRoutine(routines.WaitCharacterMoved(waypoint.GetPosition(), waypoint.radius, false, false));

		if (self.WaypointReached(waypoint))
		{
			if (!waypoint.ignoreRotation)
				yield return StartRoutine(routines.WaitCharacterLookDirection(waypoint.GetDirection()));
		}

		onComplete?.Invoke();
	}
}
