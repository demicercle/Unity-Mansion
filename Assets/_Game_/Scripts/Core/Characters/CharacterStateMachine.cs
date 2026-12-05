using System.Collections;
using System.Threading.Tasks;
using UnityEngine;

/// <summary>
/// State machine par personnage — étape 1 du remplacement de CharacterRoutines.
/// Reçoit des <see cref="CharacterCommand"/> et les exécute à la place des Assign* directs.
/// Sémantique identique à l'ancien code :
///  - commande "tracked" (ReplaceCurrent=true) : StopAll() puis exécution, le perso est
///    enregistré dans CharacterRoutines.activeInstances pendant l'exécution ;
///  - commande "fire and forget" (ReplaceCurrent=false, ex. Talk/UseItem) : lancée sans
///    interrompre la commande en cours, comme AssignTalk/AssignUseItem* avant.
/// </summary>
public class CharacterStateMachine : MonoBehaviour
{
	public static int debugMode { get; set; }

	public CharacterCommand CurrentCommand { get; private set; }
	public bool IsBusy => owner && CharacterRoutines.activeInstances.Contains(owner);

	[SerializeField] private string currentCommandName = ""; // visible dans l'inspecteur en play mode

	public event System.Action<CharacterCommand> onCommandStarted, onCommandStopped;

	private CharacterRoutines owner;
	private TaskCompletionSource<bool> idleTcs;

	private void Awake()
	{
		owner = GetComponent<CharacterRoutines>();
		if (!owner) Debug.LogError(this + " absolutely needs a CharacterRoutines!");
	}

	/// <summary>Envoie une commande à la FSM (remplace la commande en cours si cmd.ReplaceCurrent).</summary>
	public void Assign(CharacterCommand cmd)
	{
		if (owner == null || cmd == null) return;

		if (cmd.ReplaceCurrent)
		{
			StopAll();
			StartCoroutine(RunCommand(cmd));
			owner.NotifyStarted();
		}
		else
		{
			StartCoroutine(cmd.CreateRoutine(owner)); // fire and forget
		}
	}

	/// <summary>Arrête la commande trackée en cours (équivalent de l'ancien StopAllRoutines).</summary>
	public void StopAll()
	{
		if (owner && CharacterRoutines.activeInstances.Contains(owner))
		{
			StopAllCoroutines();
			CharacterRoutines.activeInstances.Remove(owner);
			CurrentCommand = null;
			currentCommandName = "";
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

	private IEnumerator RunCommand(CharacterCommand cmd)
	{
		CharacterRoutines.activeInstances.Add(owner);
		CurrentCommand = cmd;
		currentCommandName = cmd.CommandName;
		owner.SetDebugString(cmd.CommandName);
		onCommandStarted?.Invoke(cmd);
		if (debugMode > 0) Debug.Log(this + " start command " + cmd.CommandName);

		yield return StartCoroutine(cmd.CreateRoutine(owner));

		CharacterRoutines.activeInstances.Remove(owner);
		CurrentCommand = null;
		currentCommandName = "";
		onCommandStopped?.Invoke(cmd);
		owner.NotifyStopped();
		owner.SetDebugString("");
		if (debugMode > 0) Debug.Log(this + " command ended " + cmd.CommandName);
		CompleteIdle();
	}

	private void CompleteIdle()
	{
		if (!IsBusy && idleTcs != null && !idleTcs.Task.IsCompleted)
			idleTcs.SetResult(true);
	}
}
