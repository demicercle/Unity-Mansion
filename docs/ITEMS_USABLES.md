# Objets utilisables (ItemEffect)

Architecture des comportements d'objets utilisables (grenade, medkit, chips, soda, ...).
Le comportement n'est **pas** dans `ItemData` : il est délégué à un **`ItemEffect`**
(ScriptableObject) référencé par le champ `ItemData.usageEffect`.

## Flux

```
UseItemState (FSM)
  -> ItemData.UseOn(target, instigator[, worldPosition])
     -> usageEffect.Use(new ItemUseContext(item, target, instigator, worldPosition))
```

- `ItemData.LaunchProjectile` (grenade) appelle `UseOn(clone.gameObject, lanceur, destination)` :
  la cible passée à l'effet est alors le **projectile cloné**, et `worldPosition` la position visée.
- `UseItemState.UseItemOn` (medkit, chips, soda) appelle `UseOn(persoCible.gameObject, lanceur)`.

## Fichiers

```
Assets/_Game_/Scripts/Core/Items/
  ItemUseContext.cs     struct { item, target, instigator, worldPosition } + helpers GetTargetCharacter()/GetInstigatorCharacter()
  ItemEffect.cs         SO abstrait : abstract void Use(ItemUseContext ctx)
  EffectRunner.cs       singleton MonoBehaviour (DontDestroyOnLoad) : EffectRunner.Run(IEnumerator) pour les effets temporels
  Effects/
    HealEffect.cs         amount -> CharacterEntity.Heal(amount)   (réanimation gérée par Heal)
    ExtraActionsEffect.cs amount -> GiveExtraActions(amount)        (reset au Rest() de chaque tour)
    ExplosionEffect.cs    fusée lancée au LANCER (fuseSeconds), puis dégâts diceCount d diceFaces
                          à tous les persos + Destructible dans radius, VFX spawned au point d'explosion
Assets/_Game_/Resources/ItemEffects/
  Effect_Grenade.asset  ExplosionEffect : radius 3, fuse 3s, 3d6, VFX_Grenade, persos + destructibles
  Effect_Medkit.asset   HealEffect amount 5
  Effect_Chips.asset    HealEffect amount 1
  Effect_Soda.asset     ExtraActionsEffect amount 2
```

`Item_Grenade/Medkit/Chips/Soda.asset` ont chacun leur champ `usageEffect` relié à l'asset correspondant.

## Règles retenues (décidées avec le user)

- **Grenade** : lancer en cloche (trajectoire balistique du `Projectile`), **explosion 3 s après le lancer**
  (la fusée suit le projectile tant qu'il existe, sinon la dernière position connue), **rayon 3 m**,
  dégâts **3d6** (`DicePool.RollNdM(3, 6)`, RNG seedé du pool) appliqués à tous les **personnages vivants
  + props destructibles non cassés** dans le rayon, `isRanged = true`, instigateur = lanceur.
- **Medkit** : +5 PV sur un perso (y compris mort, `usableOnDead`) — `Heal` réanime si PV > 0.
- **Chips** : +1 PV sur soi-même (stack max 20).
- **Soda** : +2 actions pour le tour en cours, utilisable uniquement en tour par tour
  (`turnBasedOnly` appliqué par `UseItemState`) ; les extra actions disparaissent au `Rest()`.

## Ajouter un nouvel objet utilisable

1. Créer un asset `ItemEffect` (CreateAssetMenu "ItemEffects/...") ou un nouvel effet dérivé de `ItemEffect`.
2. Le référencer dans le champ **usageEffect** de l'asset `ItemData` concerné (Resources/Items).
3. Aucun code à toucher : `UseItemState`, le ciblage (`GameInput`), la consommation (-1, suppression
   si pile vide, `Inventory.NotifyUsed`) fonctionnent tels quels.
