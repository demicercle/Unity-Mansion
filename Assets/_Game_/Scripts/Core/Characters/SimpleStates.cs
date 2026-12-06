using System.Collections;
using UnityEngine;

/// <summary>État "Look" : le perso tourne vers une position (porté de WaitCharacterLookPosition).</summary>
public class LookState : CharacterFSMState
{
	private readonly Vector3 position;

	public LookState(Vector3 position)
	{
		this.position = position;
	}

	public override IEnumerator Run()
	{
		var dir = position - self.GetPosition();
		routines.SetDebugString("WaitCharacterLookDirection");
		self.StopAgent();

		while (dir.sqrMagnitude > Consts.MinMagnitude && !self.IsFacingDirection(dir))
		{
			self.LookDirection(dir, Time.deltaTime);
			yield return null;
		}
	}
}

/// <summary>État "UseAction" : action simple Run/Defend/Riposte (porté de WaitAction).</summary>
public class UseActionState : CharacterFSMState
{
	private readonly CharacterAction action;

	public UseActionState(CharacterAction action)
	{
		this.action = action;
	}

	public override IEnumerator Run()
	{
		routines.SetDebugString("WaitAction " + action);
		if (CharacterRoutines.debugMode > 0) Debug.Log(">> WaitAction: " + routines + " " + action);
		yield return new WaitForSeconds(CharacterRoutines.DefaultWaitSeconds * 0.25f);
		self.UseAction(action, true, null);
		yield return new WaitForSeconds(CharacterRoutines.DefaultWaitSeconds * 0.75f);
	}
}
