/// <summary>
/// Règles dépendant de la phase de jeu (GameFlow) — centralise les anciens
/// "if (GameTurnManager.Instance.IsTurnBasedMode())" dispersés dans les routines/états.
/// </summary>
public static class TurnRules
{
	public static bool IsCombat => GameTurnManager.Instance && GameTurnManager.Instance.Flow.IsCombat;

	/// <summary>
	/// Consomme les move points d'un déplacement : uniquement en phase combat (tour par tour),
	/// comme avant (0 en temps réel).
	/// </summary>
	public static void ConsumeMovement(CharacterEntity character, float deltaPos)
	{
		character.ConsumeMovePoints(IsCombat ? deltaPos : 0f, true);
	}
}
