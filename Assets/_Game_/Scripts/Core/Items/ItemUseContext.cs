using UnityEngine;

/// <summary>
/// Contexte d'utilisation d'un item, transmis à l'ItemEffect référencé par ItemData.usageEffect.
/// - target : personnage cible (UseItemOn) OU projectile cloné (lancer, ex. grenade) ;
/// - instigator : lanceur ; worldPosition : position visée au sol (lancer), sinon position de la cible.
/// </summary>
public struct ItemUseContext
{
	public readonly ItemData item;
	public readonly GameObject target;
	public readonly GameObject instigator;
	public readonly Vector3 worldPosition;

	public ItemUseContext(ItemData item, GameObject target, GameObject instigator, Vector3 worldPosition)
	{
		this.item = item;
		this.target = target;
		this.instigator = instigator;
		this.worldPosition = worldPosition;
	}

	/// <summary>Personnage lanceur (null si instigator n'est pas un perso).</summary>
	public CharacterEntity GetInstigatorCharacter() =>
		instigator && instigator.TryGetComponent(out CharacterEntity character) ? character : null;

	/// <summary>Personnage cible (null si la cible n'est pas un perso, ex. projectile).</summary>
	public CharacterEntity GetTargetCharacter() =>
		target && target.TryGetComponent(out CharacterEntity character) ? character : null;

	/// <summary>Position effective de la cible : worldPosition si non nulle, sinon position du target.</summary>
	public Vector3 GetTargetPosition() => worldPosition != Vector3.zero ? worldPosition :
		target ? target.transform.position : Vector3.zero;
}
