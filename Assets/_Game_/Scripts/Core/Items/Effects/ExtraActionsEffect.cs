using UnityEngine;

/// <summary>
/// Donne "amount" actions supplémentaires à la cible pour le tour en cours (soda +2).
/// Les extraActions sont remises à zéro par CharacterEntity.Rest() à chaque nouveau tour.
/// </summary>
[CreateAssetMenu(fileName = "ExtraActionsEffect", menuName = "ItemEffects/ExtraActions")]
public class ExtraActionsEffect : ItemEffect
{
	[SerializeField] [Min(1)] private int amount = 2;

	public override void Use(ItemUseContext ctx)
	{
		var target = ctx.GetTargetCharacter() ?? ctx.GetInstigatorCharacter();
		if (!target)
		{
			Debug.LogWarning(name + " aucune cible perso");
			return;
		}

		Debug.Log(name + " donne " + amount + " actions supplémentaires à " + target);
		target.GiveExtraActions(amount);
	}
}
