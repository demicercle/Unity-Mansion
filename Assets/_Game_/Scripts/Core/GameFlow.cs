using System;
using UnityEngine;

public enum GamePhase
{
	Loading,
	RealTime,
	CombatPlayerTurn,
	CombatEnemyTurn,
	GameOver
}

/// <summary>
/// Phase globale du jeu (étape 3 du refactor) : source de vérité explicite du mode
/// temps réel / tour par tour. Pilotée par GameTurnManager, lue via TurnRules et la FSM des persos.
/// </summary>
public class GameFlow
{
	public static int debugMode { get; set; }

	public GamePhase Phase { get; private set; } = GamePhase.Loading;

	public bool IsCombat => Phase == GamePhase.CombatPlayerTurn || Phase == GamePhase.CombatEnemyTurn;
	public bool IsPlayerTurnPhase => Phase == GamePhase.CombatPlayerTurn;

	public event Action<GamePhase, GamePhase> onPhaseChanged;

	public void EnterPhase(GamePhase newPhase)
	{
		if (Phase == newPhase) return;
		var oldPhase = Phase;
		Phase = newPhase;
		if (debugMode > 0) Debug.Log("[GameFlow] " + oldPhase + " -> " + newPhase);
		onPhaseChanged?.Invoke(oldPhase, newPhase);
	}

	public override string ToString() => "GameFlow(" + Phase + ")";
}
