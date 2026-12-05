using System.Collections;
using UnityEngine;

/// <summary>
/// État d'un personnage, exécuté par <see cref="CharacterStateMachine"/>.
/// Cycle de vie : Enter() (définit fsm/Name) → Run() (coroutine) → Exit().
/// </summary>
public abstract class CharacterFSMState
{
	public string Name { get; protected set; }
	public bool IsRunning { get; private set; }

	protected CharacterStateMachine fsm;
	protected CharacterRoutines routines => fsm.Routines;
	protected CharacterEntity self => routines.Self;

	internal void Enter(CharacterStateMachine fsm)
	{
		this.fsm = fsm;
		if (string.IsNullOrEmpty(Name)) Name = GetType().Name;
		IsRunning = true;
		OnEnter();
	}

	internal void Exit()
	{
		if (!IsRunning) return;
		IsRunning = false;
		OnExit();
	}

	public abstract IEnumerator Run();

	protected virtual void OnEnter() {}
	protected virtual void OnExit() {}

	/// <summary>Démarre une sous-routine legacy (méthode interne de CharacterRoutines) sur la FSM.</summary>
	protected Coroutine StartRoutine(IEnumerator routine) => fsm.StartCoroutine(routine);
}
}

/// <summary>
/// État temporaire qui encapsule une routine historique (CharacterRoutines.Wait*)
/// tant qu'elle n'est pas migrée dans sa propre classe d'état.
/// </summary>
public class LegacyRoutineState : CharacterFSMState
{
	private readonly System.Func<IEnumerator> routineFactory;

	public LegacyRoutineState(string name, System.Func<IEnumerator> routineFactory)
	{
		Name = name;
		this.routineFactory = routineFactory;
	}

	public override IEnumerator Run() => routineFactory();
}
