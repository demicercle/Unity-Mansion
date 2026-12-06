using System.Collections;
using UnityEngine;

/// <summary>
/// État "Move" : déplacement vers une destination navmesh.
/// Porté de CharacterRoutines.WaitCharacterMoved (losCheck=false, target=null).
/// </summary>
public class MoveState : CharacterFSMState
{
	private readonly Vector3 dest;
	private readonly float reachDistance;
	private readonly bool raycastForDestructible;
	private readonly bool losCheck;
	private readonly IAttackable target;

	public MoveState(Vector3 dest, float reachDistance, bool raycastForDestructible, bool losCheck = false, IAttackable target = null)
	{
		this.dest = dest;
		this.reachDistance = reachDistance;
		this.raycastForDestructible = raycastForDestructible;
		this.losCheck = losCheck;
		this.target = target;
	}

	public override IEnumerator Run()
	{
		var reach = Mathf.Max(reachDistance, self.GetAgent().GetMinReachDistance());

		var currentDistance = NavUtils.NavDistance(dest, self.GetPosition());
		routines.SetDebugString("MoveState " + reach.ToString("N2"));
		if (CharacterRoutines.debugMode > 0) Debug.Log("MoveState " + self + " reachDistance=" + reach + " currentDistance=" + currentDistance + " raycastForDestructible=" + raycastForDestructible);

		if (currentDistance <= reach && (!losCheck || self.LOSCheck(dest) || self.LOSCheck(target)))
		{
			if (CharacterRoutines.debugMode > 0) Debug.Log(routines + " MoveState character already at reachDistance=" + reach + ", abort");
			yield break;
		}

		var agent = self.GetAgent();
		agent.StopMovement(); // stop any movement
		agent.SetReachDistance(reach);

		if (CharacterRoutines.debugMode > 0) Debug.Log(routines + " MoveState assign destination: " + dest);
		yield return agent.AssignDestination(dest);

		if (!agent.hasDestination)
		{
			if (raycastForDestructible)
			{
				yield return fsm.StartCoroutine(routines.WaitCharacterRaycastForDestructible());
			}

			Debug.LogWarning(routines + " MoveState !agent.hasDestination");
			yield break;
		}

		var path = agent.GetCurrentPath();
		if (path.Length < 1)
		{
			Debug.LogWarning(routines + " MoveState path invalid");
			yield break;
		}

		if (CharacterRoutines.debugMode > 0) DebugDrawer.Path(path, false, Color.blue, 1.0f);
		if (CharacterRoutines.debugMode > 0) Debug.Log(routines + " MoveState agent.StartMove and SetReachDistance=" + reach);
		agent.StartMove();

		var startTime = Time.time;
		var lastDestructibleRaycast = -1f; // -1 => premier raycast immédiat
		while (true)
		{
			if (agent.ReachedDestination(dest, reach) && (!losCheck || self.LOSCheck(dest) || self.LOSCheck(target))) break; // destination reached

			routines.debugTimeout = (Time.time - startTime);

			if (routines.debugTimeout < 0.01f && !agent.IsMoving())
			{
				if (CharacterRoutines.debugMode > 0) Debug.Log(routines + " MoveState force start move");
				agent.StartMove();
			}

			agent.SetSpeed(self.InBattle() || self.InParty() ? 1.0f : CharacterRoutines.PatrolSpeedScale);

			while (self.TryGetAnimation(out var anim) && anim.IsSwitchingWeapons)
			{
				if (CharacterRoutines.debugMode > 1) Debug.Log(routines + " MoveState wait switch weapons");
				do yield return null;
				while (anim.IsSwitchingWeapons);
			}

			if (!self.IsMoving())
			{
				if (CharacterRoutines.debugMode > 0) Debug.Log(routines + " MoveState something stopped movement");
				yield break;
			}

			if (!self.HasMovePoints())
			{
				if (CharacterRoutines.debugMode > 0) Debug.Log(routines + " MoveState !HasMovePoints");
				if (self.IsControllableByPlayer()) self.FloatingText_Cant();
				agent.StopMovement();
				yield break;
			}

			if (raycastForDestructible && Time.time - lastDestructibleRaycast >= CharacterRoutines.DestructibleRaycastInterval)
			{
				lastDestructibleRaycast = Time.time;
				yield return fsm.StartCoroutine(routines.WaitCharacterRaycastForDestructible());
			}

			var oldPosition = self.GetPosition();

			if (CharacterRoutines.debugMode > 0) DebugDrawer.Path(path, false, Color.cyan);
			if (CharacterRoutines.debugMode > 0) DebugDrawer.WireArrow(oldPosition, oldPosition + agent.velocity, Vector3.one, Color.cyan, 0f);
			if (CharacterRoutines.debugMode > 0) DebugDrawer.WireDisc(dest, agent.GetRadius(), Color.cyan, 0f);

			yield return null;

			if (Time.time - startTime > CharacterRoutines.SearchPathTimeout)
			{
				Debug.LogWarning(routines + " MoveState TIMED_OUT!");
				self.FloatingText_Cant();
				self.StopAgent();
				yield break;
			}

			var newPosition = self.GetPosition();
			var deltaPos = (newPosition - oldPosition).magnitude; // TODO: use length squared and recalculate move points
			if (CharacterRoutines.debugMode > 1) Debug.Log(routines + " MoveState moving " + deltaPos);
			if (deltaPos >= CharacterRoutines.MinDeltaToMove) // character has moved
			{
				startTime = Time.time; // reset timeout
			}

			TurnRules.ConsumeMovement(self, deltaPos);
		}

		if (CharacterRoutines.debugMode > 0) Debug.Log(routines + " MoveState reached destination reachDistance=" + reach + " current navDistance=" + NavUtils.NavDistance(dest, self.GetPosition()));
		agent.StopMovement();
	}
}
