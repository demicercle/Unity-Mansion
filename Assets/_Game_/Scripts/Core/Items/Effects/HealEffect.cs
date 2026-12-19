using UnityEngine;

/// <summary>
/// Soigne la cible de "amount" PV (medkit +5, chips +1).
/// CharacterEntity.Heal gère la réanimation si la cible était morte.
/// </summary>
[CreateAssetMenu(fileName = "HealEffect", menuName = "ItemEffects/Heal")]
public class HealEffect : ItemEffect
{
	[SerializeField] [Min(0f)] private float amount = 5f;

	public override void Use(ItemUseContext ctx)
	{
		var target = ctx.GetTargetCharacter();
		if (!target)
		{
			Debug.LogWarning(name + " aucune cible perso dans " + ctx.target);
			return;
		}

		Debug.Log(name + " soigne " + target + " de " + amount);
		target.Heal(amount);
	}
}
