using System.Collections;
using System.Threading.Tasks;
using UnityEngine;

/// <summary>
/// State machine par personnage — remplace progressivement CharacterRoutines.
/// Reçoit des <see cref="CharacterCommand"/>, les convertit en <see cref="CharacterFSMState"/>
/// (les commandes non migrées passent par LegacyRoutineState) et exécute l'état courant.
/// Sémantique identique à l'ancien code :
///  - commande "tracked" (ReplaceCurrent=true) : StopAll() puis exécution, le perso est
///    enregistré dans CharacterRoutines.activeInstances pendant l'exécution ;
///  - commande "fire and forget" (ReplaceCurrent=false, ex. Talk/UseItem) : lancée sans
///    interrompre l'état en cours, comme AssignTalk/AssignUseItem* avant.
/// </summary>
public class CharacterStateMachine : MonoBehaviour
{
	public static int debugMode { get; set; }

	public CharacterFSMState CurrentState { get; private set; }
	public bool IsBusy => owner && CharacterRoutines.activeInstances.Contains(owner);

	[SerializeField] private string currentStateName = ""; // visible dans l'inspecteur en play mode

	public event System.Action<CharacterCommand> onCommandStarted, onCommandStopped;

	internal CharacterRoutines Routines => owner;

	private CharacterRoutines owner;
	private TaskCompletionSource<bool> idleTcs;

	private void Awake()
	{
		owner = GetComponent<CharacterRoutines>();
		if (!owner) Debug.LogError(this + " absolutely needs a CharacterRoutines!");
	}

	/// <summary>Envoie une commande à la FSM (remplace l'état en cours si cmd.ReplaceCurrent).</summary>
	public void Assign(CharacterCommand cmd)
	{
		if (owner == null || cmd == null) return;

		if (cmd.ReplaceCurrent)
		{
			StopAll();
			var state = cmd.CreateState(this);
			state.Enter(this);
			StartCoroutine(RunState(cmd, state));
			owner.NotifyStarted();
		}
		else
		{
			var untracked = cmd.CreateState(this); // fire and forget
			untracked.Enter(this);
			StartCoroutine(RunUntracked(untracked));
		}
	}

	/// <summary>Arrête l'état tracké en cours (équivalent de l'ancien StopAllRoutines).</summary>
	public void StopAll()
	{
		if (owner && CharacterRoutines.activeInstances.Contains(owner))
		{
			StopAllCoroutines();
			if (CurrentState != null)
			{
				CurrentState.Exit();
				CurrentState = null;
			}
			CharacterRoutines.activeInstances.Remove(owner);
			currentStateName = "";
			owner.NotifyStopped();
			CompleteIdle();
		}
	}

	/// <summary>Task résolue quand la FSM est idle (pour remplacer les "while (AnyActive()) yield return null;").</summary>
	public Task WaitUntilIdle()
	{
		if (!IsBusy) return Task.CompletedTask;
		if (idleTcs == null || idleTcs.Task.IsCompleted) idleTcs = new TaskCompletionSource<bool>();
		return idleTcs.Task;
	}

	/// <summary>Version coroutine de WaitUntilIdle() (remplace les boucles "while (AnyActive()) yield return null;").</summary>
	public IEnumerator WaitUntilIdleRoutine()
	{
		while (IsBusy) yield return null;
	}

	private IEnumerator RunUntracked(CharacterFSMState state)
	{
		yield return StartCoroutine(state.Run());
		state.Exit();
	}

	private IEnumerator RunState(CharacterCommand cmd, CharacterFSMState state)
	{
		CharacterRoutines.activeInstances.Add(owner);
		CurrentState = state;
		currentStateName = state.Name;
		owner.SetDebugString(state.Name);
		onCommandStarted?.Invoke(cmd);
		if (debugMode > 0) Debug.Log(this + " enter state " + state.Name);

		yield return StartCoroutine(state.Run());

		state.Exit();
		CharacterRoutines.activeInstances.Remove(owner);
		CurrentState = null;
		currentStateName = "";
		onCommandStopped?.Invoke(cmd);
		owner.NotifyStopped();
		owner.SetDebugString("");
		if (debugMode > 0) Debug.Log(this + " exit state " + state.Name);
		CompleteIdle();
	}

	private void CompleteIdle()
	{
		if (!IsBusy && idleTcs != null && !idleTcs.Task.IsCompleted)
			idleTcs.SetResult(true);
	}
}
