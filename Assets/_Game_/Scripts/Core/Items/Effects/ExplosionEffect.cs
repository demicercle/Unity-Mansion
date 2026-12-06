using System.Collections;
using UnityEngine;

/// <summary>
/// Explosion (grenade) : ItemData.LaunchProjectile appelle UseOn avec le projectile cloné ;
/// la fusée démarre au LANCER et, après fuseSeconds, des dégâts = diceCount d diceFaces (3d6)
/// sont infligés à tous les personnages et destructibles dans radius (isRanged = true,
/// instigateur = lanceur). Le VFX est spawnné au point d'explosion.
/// </summary>
[CreateAssetMenu(fileName = "ExplosionEffect", menuName = "ItemEffects/Explosion")]
public class ExplosionEffect : ItemEffect
{
	[SerializeField] [Min(0.1f)] private float radius = 3f;
	[SerializeField] [Min(0f)] private float fuseSeconds = 3f;
	[SerializeField] [Min(1)] private int diceCount = 3;
	[SerializeField] [Min(2)] private int diceFaces = 6;
	[SerializeField] private GameObject vfxPrefab;
	[SerializeField] private bool damageCharacters = true;
	[SerializeField] private bool damageDestructibles = true;

	public override void Use(ItemUseContext ctx) => EffectRunner.Run(FuseRoutine(ctx));

	private IEnumerator FuseRoutine(ItemUseContext ctx)
	{
		var projectile = ctx.target; // projectile cloné (null si UseOn direct)
		var explosionPosition = ctx.GetTargetPosition();
		if (projectile) explosionPosition = projectile.transform.position;

		// la fusée court depuis le lancer : on suit le projectile tant qu'il existe
		var elapsed = 0f;
		while (elapsed < fuseSeconds)
		{
			elapsed += Time.deltaTime;
			if (projectile) explosionPosition = projectile.transform.position;
			yield return null;
		}

		Explode(explosionPosition, ctx.GetInstigatorCharacter());

		// la grenade ne doit pas rester au sol après l'explosion
		if (projectile)
		{
			if (projectile.TryGetComponent(out Projectile p))
				p.DestroyNow();
			else
				Destroy(projectile);
		}
	}

	public void Explode(Vector3 position, CharacterEntity instigator)
	{
		var damage = DicePool.RollNdM(diceCount, diceFaces);
		Debug.Log(name + " Explose à " + position + " rayon=" + radius + " dégâts=" + damage + " (" + diceCount + "d" + diceFaces + ") par " + instigator);

		if (vfxPrefab) Instantiate(vfxPrefab, position, Quaternion.identity);

		if (damageCharacters)
		{
			foreach (var character in CharacterEntity.AllCharacters)
			{
				if (!character || character.IsDead()) continue;
				if (Vector3.Distance(position, character.GetCenterPosition()) <= radius)
					character.TakeDamage(new DamageInfo { amount = damage, isRanged = true }, instigator);
			}
		}

		if (damageDestructibles)
		{
			foreach (var destructible in Destructible.allInstances)
			{
				if (!destructible || destructible.IsBroken()) continue;
				if (Vector3.Distance(position, destructible.GetCenterPosition()) <= radius)
					destructible.TakeDamage(new DamageInfo { amount = damage, isRanged = true }, instigator);
			}
		}
	}
}
