using System.Collections;
using UnityEngine;

/// <summary>
/// État "Interact" : se déplacer jusqu'à un PropComponent (via waypoint si fourni) puis interagir.
/// Porté de CharacterRoutines.WaitCharacterInteract / WaitCharacterInteractAtWaypoint / WaitCharacterInteractAtPosition.
/// </summary>
public class InteractState : CharacterFSMState
{
	private readonly PropComponent prop;
	private readonly Waypoint waypoint; // null = recherche du meilleur waypoint via l'agent

	public InteractState(PropComponent prop, Waypoint waypoint = null)
	{
		this.prop = prop;
		this.waypoint = waypoint;
	}

	public override IEnumerator Run()
	{
		routines.SetDebugString("WaitCharacterInteract");
		if (CharacterRoutines.debugMode > 0) Debug.Log(self + " WaitCharacterInteract " + prop);

		var agent = self.GetAgent();
		agent.StopMovement(); // force agent to stop while calculating destination path

		var foundWaypoint = waypoint;
		if (foundWaypoint == null)
		{
			yield return agent.AssignWaypointDestinationAsync(prop);
			foundWaypoint = agent.GetBestWaypoint();
		}

		if (foundWaypoint != null)
		{
			yield return StartRoutine(InteractAtWaypoint(foundWaypoint));
		}
		else
		{
			yield return StartRoutine(InteractAtPosition(prop.GetPosition()));
		}
	}

	private IEnumerator InteractAtWaypoint(Waypoint foundWaypoint)
	{
		var destination = foundWaypoint.GetPosition();
		var direction = foundWaypoint.GetDirection();
		var reachRadius = foundWaypoint.radius;

		var agent = self.GetAgent();
		agent.SetReachDistance(reachRadius);

		yield return StartRoutine(routines.WaitCharacterMoved(destination, reachRadius, false, false)); // assign interact

		if (CharacterRoutines.debugMode > 0) Debug.Log(routines + " InteractAtWaypoint prop=" + prop + " waypoint=" + foundWaypoint + " reachRadius=" + reachRadius);
		if (agent.ReachedDestination(destination, reachRadius))
		{
			if (self.CanInteract())
			{
				while (!self.IsFacingDirection(direction))
				{
					self.LookDirection(direction, Time.deltaTime);
					yield return null;
				}

				self.UseAction(prop.GetInteractAction(), true, prop);
				yield return prop.WaitInteraction(self);

				prop.InteractedBy(self);

				do
				{
					yield return null;
				} while (!prop.AnimFinished());
			}
			else
			{
				self.FloatingText_Cant();
			}
		}
		else if (CharacterRoutines.debugMode > 0)
		{
			Debug.Log(routines + " not at reach: ");
		}
	}

	private IEnumerator InteractAtPosition(Vector3 destination)
	{
		var direction = Vector3.Scale(new Vector3(1, 0, 1), (destination - self.GetPosition()).normalized);
		var reachRadius = self.GetRadius() + prop.GetRadius();

		var agent = self.GetAgent();
		agent.SetReachDistance(reachRadius);

		if (!self.TryGetClosestNavigablePosition(destination, out destination))
		{
			Debug.LogWarning(routines + " cannot find navigable position");
			self.FloatingText_Cant();
			yield break;
		}

		yield return StartRoutine(routines.WaitCharacterMoved(destination, reachRadius, false, false)); // interact @position
		yield return null;

		if (CharacterRoutines.debugMode > 0) Debug.Log(routines + " InteractAtPosition " + prop + " check reach destination");
		if (agent.ReachedDestination(destination, reachRadius))
		{
			if (self.CanInteract())
			{
				while (!self.IsFacingDirection(direction))
				{
					self.LookDirection(direction, Time.deltaTime);
					yield return null;
				}

				self.UseAction(prop.GetInteractAction(), true, prop);
				yield return prop.WaitInteraction(self);

				prop.InteractedBy(self);

				do
				{
					yield return null;
				} while (!prop.AnimFinished());
			}
			else
			{
				self.FloatingText_Cant();
			}
		}
		else if (CharacterRoutines.debugMode > 0)
		{
			Debug.Log(routines + " not at reach");
		}
	}
}
