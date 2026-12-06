# Refactor de la gestion des animations — proposition d'architecture

Branche : `vibe/anim-refactor-44f3d5`
Objectif : un système robuste pour intégrer rapidement des animations **par personnage/créature**, pilotées par les **actions** (déplacement, changer d'arme, utiliser/lancer un objet, ouvrir une porte/interagir, attaquer, mort/réveil, dégâts, visée…).

---

## 1. Diagnostic de l'existant

### 1.1 Les 3 couches actuelles

| Composant | Rôle | Fichier |
|---|---|---|
| `CharacterAnimation` (598 lignes, sur `CharacterBase.prefab`) | Façade animation du perso : s'abonne à ~12 events de `CharacterEntity`, pilote les triggers, gère le switch d'arme, la visibilité des `WeaponRenderer`, l'attente d'events d'animation | `Core/Characters/CharacterAnimation.cs` |
| `CharacterAnimationEvent` (48 lignes, sur le GO de l'Animator) | Récepteur des *animation events* Unity (clips) → `UnityEvent`s + `Action<EventType>` | `Core/Characters/CharacterAnimationEvent.cs` |
| `RPGAnimationHandler` (1081 lignes, uniquement sur `PC_RPGCharacter`) | Pont vers le pack ExplosiveLLC : chorégraphie sheath/unsheath via `CoroutineQueue`, params entiers (`Weapon`, `WeaponSwitch`, `Side`…), triggers du pack, aim, emotes | `Core/Renderers/RPGAnimationHandler.cs` |

### 1.2 Deux mécanismes parallèles qui se chevauchent

- Un mécanisme **"chaînes de paramètres"** sérialisées par prefab (`Parameters` struct, marqué `// TODO: get rid of this`) :
  - `PC_Zombi` : `moving=Moving`, `attackTrigger=Attack`, `deathTrigger=Death`, `getHitTrigger=GetHit`, `reviveTrigger=Revive`, `detectEnemyTrigger=Scream` → correspond au `ZombiAnimator.controller` (params `Moving, Attack, Death, GetHit, Scream, Revive`).
  - `PC_RPGCharacter` : `moving=Moving`, `velocityX=Velocity X`, `velocityZ=Velocity Z` → correspond au `RPG-Character-Animation-Controller` (27 params).
- Un mécanisme **pack ExplosiveLLC** (`RPGAnimationHandler`) avec ses propres noms hardcodés (`AnimationParameters` = `Animator.StringToHash` statiques) — actif seulement si le champ `rpgAnimationHandler` est assigné.

Conséquence : selon le prefab, c'est l'un OU l'autre qui pilote (ex. `OnDamaged` fait `TrySetTrigger(parameters.getHitTrigger)` **et** `rpgAnimationHandler.GetHit()` — un seul des deux est effectif). Double chemin = confusion + risque de double déclenchement si les deux sont remplis.

### 1.3 Problèmes relevés

1. **Noms de paramètres en chaînes libres**, sérialisés à la main dans chaque prefab variant. Une faute de frappe = no-op silencieux (`TrySet*` retourne false sur chaîne vide) ou warning perdu. Des champs **orphelins** traînent encore dans les prefabs (`parameters.combatTrigger`, `parameters.weapon/trigger/triggerNumber` — commentés dans le struct).
2. **Attente d'events non sûre** : liste partagée `waitForEvents` ; `OnCharacterAnimationEvent` fait `waitForEvents.Clear()` sur n'importe quel event attendu → deux `WaitEvents` concurrents s'écrasent mutuellement. API coroutine (`WaitEvent`/`WaitEvents`/`IsWaitingEvents`) alors que le reste du projet est passé en async (`AsyncWait`, `WaitUntilDone`…).
3. **Switch d'arme éclaté sur 3 mécanismes de concurrence** : coroutine `DoWeaponSwitch` (stoppée par nom de chaîne `StopCoroutine("DoWeaponSwitch")`), `CoroutineQueue` interne au handler, et **boucles de polling** `while (anim.IsSwitchingWeapons) yield return null;` dans ~8 sites (`AttackStates`, `MoveState`, `MovementStates`, `UseItemState`, `MiscStates`, `CharacterRoutines.YieldWeaponSwitch`, `CharacterBrain`, `GameTurnManager` via `AsyncWait.DoWhile`).
4. **`OnUseAction` en if/else + `actionType.ToString().Contains("Item")`** : pas de mapping action→anim explicite ; `Interact` (ouvrir une porte) n'a **aucune** animation déclenchée côté personnage, alors que `PropComponent.DoWaitInteractionEvent` attend un event d'anim du personnage (`animationEvent`) et retombe sur un `triggerDelay` fixe.
5. **Bug d'abonnement** : `OnDisable` fait `detection.onCharacterDetected += OnCharacterDetected;` (au lieu de `-=`) → fuite / double abonnement.
6. **`CharacterAnimationEvent.Hit()` appelle `OnHit()` sur TOUS les `WeaponRenderer` enfants**, pas seulement l'arme en main.
7. **Mort via `InvokeRepeating("DelayedDeath"…)`** (chaîne) dans le handler ; `activeInstances` statique écrite mais jamais lue ; `OnGUI` debug par perso ; `LateUpdate` écrit les params de mouvement à chaque frame par perso (OK mais non mis en cache : `SetFloat(string)` à chaque frame).
8. **Nouveau personnage = édition manuelle de prefab** (chaînes + `eventTypes`), aucune validation, aucun profil réutilisable.

### 1.4 Surface d'API utilisée par les appelants (à préserver)

- `CharacterEntity.TryGetAnimation(out anim)` + `WaitAnimationEvent(EventType)` (fallback `WaitForSeconds(defaultAttackHitTime)` si pas d'anim/Hit).
- États FSM : `anim.SwitchWeapons(bool)`, `anim.SwitchWeapon(Weapon)`, `anim.IsSwitchingWeapons`, `anim.WaitEvent/WaitEvents(...)`, `anim.IsWaitingEvents`, `anim.GetReloadAnimDuration()`, `anim.GetWeaponRenderers()`, `anim.WeaponsSwitched()`, `anim.WeaponChanged()`.
- `GameTurnManager` : polling `IsSwitchingWeapons`, `SwitchWeapons(false/true)` aux changements de phase.
- `CharacterAgent.LateUpdate` : coupe le suivi de path A* pendant le switch.
- `PropComponent` : `anim.HasAnimationEvent(e)` + `anim.WaitEvent(e)` (synchro ouverture de porte).
- `ItemData.LaunchProjectile` / `HideInFog` / `CharacterRoutines.ProcessLastShootResults` : `anim.GetWeaponRenderers()` (`OnShoot`, `Projectile`, layers).
- Console : `debug_anim` → `CharacterAnimation.debugMode`.

---

## 2. Architecture proposée

### 2.1 `AnimationProfile` (ScriptableObject) — le cœur "data-driven"

Un asset par type de créature, ex. `Resources/AnimationProfiles/Profile_Humanoid.asset`, `Profile_Zombi.asset` :

```csharp
[CreateAssetMenu(menuName = "Game/Animation Profile")]
public class AnimationProfile : ScriptableObject
{
    [Header("Contrôleur")]
    public RuntimeAnimatorController animatorController; // optionnel (override)
    public bool useRpgPackDriver;                           // true = ExplosiveLLC (humanoïdes)

    [Header("Mouvement (écrits chaque frame)")]
    public string movingBool = "Moving";
    public string velocityXFloat = "Velocity X";
    public string velocityZFloat = "Velocity Z";
    public float velocityScale = 1f;

    [Header("Réactions")]
    public string getHitTrigger = "GetHit";
    public string deathTrigger  = "Death";
    public string reviveTrigger = "Revive";
    public string detectEnemyTrigger = "Scream";

    [Header("Armes")]
    public string switchOnTrigger, switchOffTrigger, instantSwitchTrigger;
    public float switchWeaponExtraTime = 0.5f;
    public float waitToRelaxTime = 3f;      // retour à "relax" hors combat
    public float itemUsedTime = 1.2f;       // délai avant re-switch après usage d'item
    public float reloadAnimDuration = 2f;

    [Header("Action -> animation")]   // ← la clé du "rapide à intégrer"
    public List<ActionAnim> actions = new();
    // ActionAnim { CharacterAction action; string trigger; EventType waitEvent; float fallbackDuration; }

    [Header("Events émis par les clips (animation events)")]
    public List<CharacterAnimation.EventType> eventTypes = new();
}
```

- **Ajouter une action animée = ajouter une ligne dans l'asset**, zéro code. Ex. : `Interact → trigger "Activate" (emote pack) + waitEvent Hit`, `DrinkItem → "Drink"`, `PickupItem → "Pickup"`, `LaunchItem → "Throw"/custom`, `Attack → "Attack" + wait Hit/Shoot`, `Run → "Sprint"`…
- **Validation** : à l'`Awake`, chaque nom non vide est comparé aux `animator.parameters` (hash) → warning unique avec le nom du perso si inconnu. Côté éditeur : inspector custom avec **dropdowns peuplées depuis le contrôleur assigné** (plus de faute de frappe possible).
- Profil par défaut `AnimationProfile.Default` (tous triggers vides) pour les persos sans anims → fallback `defaultAttackHitTime` préservé.

### 2.2 `CharacterAnimation` refactoré — façade unique orientée "actions"

Le composant garde son nom (les prefabs ne changent pas), mais :

- charge son `AnimationProfile` (champ sérialisé, ou auto-résolu via `characterData` dans `Resources/AnimationProfiles/`), remplace le struct `Parameters` + `eventTypes` + timings sérialisés (migration par editor script qui génère les assets depuis les valeurs actuelles des prefabs).
- **Nouvelles API awaitables** (cohérentes avec `CharacterBrain.WaitUntilDone()` / `AsyncWait`) :
  - `Task PlayActionAsync(CharacterAction action, object args = null, float timeout = Consts.CharacterAnimTimeout)` — pose le trigger du profil, attend l'`EventType` mappé (Hit/Shoot/…) via TCS, sinon `fallbackDuration`. Remplace `WaitAnimationEvent` + le fallback `defaultAttackHitTime`.
  - `void PlayAction(CharacterAction action, object args = null)` — version "fire and forget" branchée sur l'event `onUseAction` existant (rétro-compatible).
  - `Task SwitchWeaponsAsync(bool ready)` / `Task SwitchWeaponAsync(Weapon w)` — le switch d'arme devient une Task ; `IsSwitchingWeapons` reste exposé comme `!currentSwitchTask.IsCompleted` pour les sites non migrés.
  - `Task WaitEventAsync(EventType e, float timeout)` — **une TCS par EventType** (plus de liste partagée qui se fait vider par un autre waiter).
  - `Task WaitUntilIdleAsync()` — switch d'arme terminé + aucun event en attente (remplace le `AsyncWait.DoWhile(IsSwitchingWeapons)` du `GameTurnManager`).
- **Mouvement** : `LateUpdate` écrit via des `int` hashés mis en cache (`Animator.StringToHash` une fois dans `Awake`), plus de `SetFloat(string)` par frame.
- **Events d'anim** : `CharacterAnimationEvent` reste le récepteur Unity, mais délègue à `CharacterAnimation.RegisterAnimationEvent(EventType)` qui complète le TCS du type. `Hit()` ne notifie que les `WeaponRenderer` dont `rpgWeapon == weaponInHand` (fallback : tous si aucun).

### 2.3 Un driver derrière une interface (unifie les 2 mécanismes)

```csharp
public interface IAnimationDriver
{
    bool IsAvailable { get; }
    void Attack(Weapon w);
    void GetHit();
    void Death();
    void Revive();
    void Aim(bool on, Vector3 target, float bowPull);
    void Reload();
    Task SwitchWeaponAsync(Weapon w);   // chorégraphie sheath/unsheath
    bool IsSwitchingWeapons { get; }
}
// SimpleAnimatorDriver : pose les triggers du profil (cas zombi)
// RpgPackDriver       : encapsule RPGAnimationHandler (cas humanoïdes pack)
```

`CharacterAnimation` choisit le driver selon `profile.useRpgPackDriver` / présence du handler → tous les `if (rpgAnimationHandler)` disparaissent du code principal. Le `RPGAnimationHandler` reste en étape 1 (il fonctionne), mais n'est plus appelé que via le driver ; étape ultérieure : le remplacer par un driver qui pose directement les params connus du pack (suppression du `CoroutineQueue`, des `StopCoroutine("…")`, du `InvokeRepeating`).

### 2.4 Mapping actions complètes (couvre la demande)

| Action / situation | Mécanisme proposé |
|---|---|
| Déplacement | params mouvement du profil (hashés, LateUpdate) |
| Run | `actions[Run].trigger` |
| Attack | `actions[Attack]` + driver.Attack + attente Hit/Shoot via `PlayActionAsync` |
| Changer d'arme / item en main | `SwitchWeaponsAsync` (profil : triggers switch + timings) |
| UseItem / DrinkItem / GiveItem | `actions[…]` (pack : emote `Drink`, etc.) |
| LaunchItem (grenade…) | `actions[LaunchItem]` + `WeaponRenderer.RightItem` (inchangé) |
| PickupItem / DropItem | `actions[…]` (pack : emote `Pickup`) |
| **Interact / ouvrir une porte** | `actions[Interact].trigger` (pack : emote `Activate`) + `PropComponent` attend déjà `EventType` du perso → synchro réelle au lieu du `triggerDelay` |
| Reload | `actions[Reload]` + `reloadAnimDuration` |
| Dégâts / mort / réveil / détection ennemi | triggers `getHit/death/revive/detectEnemy` du profil |
| Visée (arc/fusil) | driver.Aim (pack : AimHorizontal/AimVertical/BowPull) |

`OnUseAction` devient un simple routeur : `PlayAction(actionType, args)` ; le `ToString().Contains("Item")` est supprimé (mapping explicite dans le profil, ou set `itemActions`).

---

## 3. Plan de migration (incrémental, comportement préservé)

| Étape | Contenu | Fichiers impactés |
|---|---|---|
| **1** | `AnimationProfile` SO + éditeur (dropdowns depuis le contrôleur) + script de migration qui lit les prefabs actuels (`PC_Zombi`, `PC_RPGCharacter`…) et génère les assets `Profile_*` ; `CharacterAnimation` charge le profil, cache les hashs, valide les noms ; champs sérialisés actuels gardés en fallback | nouveau `Core/Animations/AnimationProfile.cs`, `Editor/AnimationProfileInspector.cs`, `Editor/MigrateAnimationProfiles.cs` ; `CharacterAnimation.cs` |
| **2** | Attente d'events en TCS par type : `WaitEventAsync`, `PlayActionAsync` ; migration des appelants (`AttackStates`, `UseItemState`, `MiscStates`, `PropComponent`, `CharacterEntity.WaitAnimationEvent`) ; fix du `+=` dans `OnDisable` ; `Hit()` ciblé sur l'arme en main ; retrait de la liste `waitForEvents` partagée | `CharacterAnimation.cs`, `CharacterAnimationEvent.cs`, états FSM, `PropComponent.cs`, `CharacterEntity.cs` |
| **3** | Switch d'arme awaitable : `SwitchWeaponsAsync`/`SwitchWeaponAsync` (Task), `WaitUntilIdleAsync()` ; migration des 8 boucles `while (IsSwitchingWeapons)` vers `await` ; `StopCoroutine("DoWeaponSwitch")` → handle de coroutine ; interface `IAnimationDriver` + `SimpleAnimatorDriver`/`RpgPackDriver` | `CharacterAnimation.cs`, `RPGAnimationHandler.cs`, `AttackStates`, `MoveState`, `MovementStates`, `UseItemState`, `MiscStates`, `CharacterRoutines`, `CharacterBrain`, `GameTurnManager`, `CharacterAgent` |
| **4** | API action-driven complète : `PlayAction/PlayActionAsync(CharacterAction, args)` + table `actions` du profil couvrant **Interact/UseItem/LaunchItem/Drink/Pickup/Drop/Give/Reload** ; `OnUseAction` = routeur ; nouveau perso = 1 prefab variant + 1 asset profil | `AnimationProfile.cs`, `CharacterAnimation.cs`, `UseItemState`, états d'interaction, `PropComponent` |
| **5** (optionnel) | Nettoyage : suppression des champs orphelins dans les prefabs (`combatTrigger`, `weapon`, `trigger`, `triggerNumber`), remplacement de `RPGAnimationHandler` par un driver direct sur les params du pack, suppression de `activeInstances`/`OnGUI` debug ou déplacement dans un overlay debug global | prefabs, `RPGAnimationHandler.cs`, `CharacterAnimation.cs` |

Chaque étape est testable seule (comportement identique), commit par étape sur la branche, comme les refactors précédents.

### 3.1 Risques / points d'attention

- Les *animation events* (Hit/Shoot/WeaponSwitch) viennent des **clips** : le profil déclare seulement lesquels existent (`eventTypes`) — si un clip n'émet pas l'event, le timeout (`Consts.CharacterAnimTimeout` = 5s, ou `fallbackDuration`) s'applique, comme aujourd'hui.
- Le switch d'arme du pack (1 main / 2 mains / dual / sheath location) est une vraie chorégraphie : on garde `RPGAnimationHandler` encapsulé en étape 1–3, on ne le réécrit pas à l'aveugle.
- `WeaponRenderer` (visibilité des armes/objets en main, `OnShoot`/`OnHit`, lignes de visée) reste tel quel, exposé via `GetWeaponRenderers()`.
- Les persos sans `CharacterAnimation` continuent de fonctionner (`TryGetAnimation` false → fallbacks existants).

---

## 4. Résumé pour intégration rapide d'une nouvelle créature (objectif final)

1. Créer le prefab variant de `CharacterBase` (Animator + son contrôleur).
2. Créer `Profile_<Creature>.asset` : renseigner les dropdowns (noms validés contre le contrôleur) + la table action→trigger.
3. Assigner le profil sur le composant `CharacterAnimation` du prefab.
4. Zéro code : déplacement, attaques, items, interactions, mort… sont animés via `PlayAction`.

---

## 5. Suivi d'implémentation (branche `vibe/anim-profile-44f3d5`)

- [x] **Étape 1** : `AnimationProfile` SO (`Scripts/Core/Animations/AnimationProfile.cs`) + inspector à dropdowns (`Editor/AnimationProfileEditor.cs`) + menu de migration (`Editor/MigrateAnimationProfiles.cs`) ; `CharacterAnimation` charge le profil (`ApplyProfile`), valide les noms de params contre le contrôleur (warning) et cache les hashs (`LateUpdate` en hash int) ; profils générés `Resources/AnimationProfiles/Profile_Zombi.asset` / `Profile_RPGCharacter.asset` et assignés sur `PC_Zombi` / `PC_RPGCharacter` (les autres prefabs de persos en héritent via les variants). Sans profil assigné, comportement legacy inchangé.
- [x] **Étape 2** : attente d'events en **TCS par type** (`_eventWaiters` dict) — `WaitEventAsync`/`WaitEventsAsync` (Task<bool>, timeout en temps de jeu comme avant, `false` si mort/timeout) ; les anciennes API coroutine (`WaitEvent`/`WaitEvents`/`IsWaitingEvents`) sont conservées en ponts (`WaitBridge`) donc les états FSM (`AttackStates`, `UseItemState`, `MiscStates`, `PropComponent`) continuent de fonctionner ; `CharacterEntity.DoWaitAnimationEvent` passe par `WaitEventAsync` ; plus de liste `waitForEvents` partagée (un waiter Hit n'écrase plus un waiter Shoot) ; waiters débloqués à la mort (`OnDead`) et au disable ; fix du `+=` -> `-=` dans `OnDisable` (fuite d'abonnement `onCharacterDetected`) ; `CharacterAnimationEvent.Hit()` -> `CharacterAnimation.NotifyHit()` ciblé sur l'arme en main (fallback: tous les renderers). `PlayActionAsync` arrive à l'étape 4 avec la table `actions` du profil.
- [x] **Étape 3** : switch d'arme **awaitable** — `SwitchWeaponsAsync`/`SwitchWeaponAsync`/`WaitSwitchDoneAsync` (Task), pont coroutine `WaitSwitchDone()` pour les états FSM, `WaitUntilIdleAsync()`/`IsIdle` ; `StopCoroutine("DoWeaponSwitch")` remplacé par un handle `_weaponSwitchRoutine` + `StopWeaponSwitchRoutine()` (qui reset aussi `isSwitchingWeapons`, évite un flag bloqué) ; les 7 boucles `do yield return null; while (IsSwitchingWeapons)` migrées (`AttackStates` x2, `MoveState`, `MovementStates`, `UseItemState`, `MiscStates`, `CharacterRoutines.YieldWeaponSwitch`, `CharacterBrain`) ; nouveau `IAnimationDriver` (`Scripts/Core/Animations/AnimationDrivers.cs`) : `RpgPackAnimationDriver` encapsule `RPGAnimationHandler`, `NullAnimationDriver` pour les créatures sans pack — tous les `if (rpgAnimationHandler)` de `CharacterAnimation` passent par `_driver`.
- [x] **Étape 4** : API **action-driven** — `PlayAction(CharacterAction, args)` (fire-and-forget, routeur de `OnUseAction`) et `PlayActionAsync(...)` (joue l'action puis attend l'`EventType` de la table `actions` du profil, sinon `fallbackDuration`) ; trigger résolu via la table `actions` du profil (fallback legacy run/attack) ; `IsItemAction()` explicite (remplace `actionType.ToString().Contains("Item")`) ; `IAnimationDriver.PlayAction(action)` : emotes du pack mappées — Interact→`Activate()` (ouvrir une porte/levier), PickupItem→`Pickup()`, DrinkItem→`Drink()`, Reload→`Reload()` ; tables `actions` remplies dans `Profile_Zombi` (Attack→trigger `Attack` + waitEvent Hit) et `Profile_RPGCharacter` (Interact fallback 1.2s, Reload fallback 2s, items…). Nouvelle anim pour une action = une ligne dans l'asset profil.
- [ ] Étape 5 : nettoyage (champs orphelins des prefabs, `RPGAnimationHandler` encapsulé).
