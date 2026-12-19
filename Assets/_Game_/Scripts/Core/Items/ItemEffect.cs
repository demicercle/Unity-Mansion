using UnityEngine;

/// <summary>
/// Comportement d'un objet utilisable (grenade, medkit, chips, soda, ...).
/// Asset référencé par ItemData.usageEffect ; ItemData.UseOn() délègue ici.
/// Un nouvel objet utilisable = un nouvel asset ItemEffect, sans code.
/// Les effets temporels (fusée d'explosion, ...) lancent leurs coroutines via EffectRunner.
/// </summary>
public abstract class ItemEffect : ScriptableObject
{
	public abstract void Use(ItemUseContext ctx);
}
