# Proposition d'architecture : remplacer `CharacterRoutines` par une vraie state machine (temps réel ⇄ tour par tour)

Branche : `vibe/audit-safe-fixes-44f3d5` (base `dev-level-1-retake`).
Document de proposition — aucun code branché pour l'instant.

## 1. Diagnostic de l'existant

### `CharacterRoutines` aujourd'hui (1 282 lignes)

- Un `MonoBehaviour` par personnage. Toute l'API publique est une méthode `Assign*` qui démarre une **coroutine monolithique** :
  `AssignMoveAndAttack`, `AssignShootAt`, `AssignPerformAttack`, `AssignInteract`, `AssignInteractAtWaypoint`,
  `AssignMoveToDestination`, `AssignMoveToWaypoint`, `AssignUseAction`, `AssignLookPosition`, `AssignUseItemOn`,
  `AssignUseItemAt`, `AssignGiveItem`, `AssignDropItem`, `AssignReloadWeapon`, `Leader_Assign*`, `AssignFollows`, `StopAllRoutines`.
- File d'attente **globale et statique** : `static List<CharacterRoutines> activeInstances` + `_WaitComplete()`
  (`while (activeInstances[0] != this) yield return null;`) → **une seule routine tourne à la fois dans tout le niveau**,
  même en temps réel.
- Annulation brutale : `StopAllRoutines()` → `StopAllCoroutines()` (tue aussi les coroutines utilitaires internes).
- Chaque routine embarque ses propres attentes : switch d'arme, look-at, recherche de chemin (`agent.AssignDestination`),
  boucle de déplacement avec conso de move points, LOS, événements d'anim (Hit/Shoot), timeouts (`SearchPathTimeout`).
- Le mode temps réel / tour par tour est disséminé dans le code des routines :
  `GameTurnManager.Instance.IsTurnBasedMode()` (conso des move points, `TurnBasedOnly` des items, flag `useAction` passé par l'appelant…).

### `GameTurnManager` aujourd'hui (872 lignes)

- Deux grosses coroutines imbriquées `RealTimeCoroutine()` / `TurnBasedCoroutine()` pilotées par `MainCoroutine()`
  (lancée/arrêtée par string : `StartCoroutine("MainCoroutine")` — corrigé en handle sur cette branche).
- Attentes par boucles `yield return null` : `WaitRoutines()` (attend `CharacterRoutines.AnyActiveRoutines()` + `waitTime`),
  `DoWaitNavigationDirty()`.
- Le tour par tour : boucle sur les PJ puis sur chaque PNJ (`otherBrain.StartThink()`, `while (otherBrain.IsThinking)`),
  focus caméra, `DicePool.RollNewDice()` au début/fin de tour.

### `CharacterBrain` (IA)

- Enchaîne des `Assign*` puis boucle `while (_selfCharacter.Routines.AnyActive()) { yield return null; }`.

### Problèmes structurels constatés

1. Pas de machine à états : l'« état » d'un perso est implicite (quelle coroutine tourne), lisible seulement via `debugString`.
2. Le temps réel vs tour par tour n'est pas un état, c'est des `if` partout → le cœur du gameplay (qui peut agir, quand, à quel coût) est illisible.
3. File globale statique = couplage total entre personnages + GTM ; `StopAllCoroutines` rend l'annulation non sûre.
4. Coroutines imbriquées profondes (`yield return StartCoroutine(...)`) → stack de logique illisible, timeouts à la main.
5. Impossible à tester unitairement (pas d'asmdef), et la logique de tour est noyée dans le chargement de scènes.

## 2. Architecture cible

Deux niveaux de state machine, clairement séparés :

```
┌────────────────────────────┐
│ GameFlow (global, 1×)      │  phases : Loading → RealTime ⇄ CombatTurnBased → GameOver
│  - dans GameTurnManager    │  transitions sur événements (détection, mort, fin de tour…)
└────────────┬───────────────┘
             │ phase + règles (qui peut agir, coût des actions, relance de dé…)
┌────────────▼───────────────┐
│ CharacterStateMachine      │  1 par personnage
│  états : Idle, WaitTurn,   │  commandes = « intentions » (Move, Attack, UseItem…)
│  Following, Moving,        │  chaque état = une classe qui sait faire SON action
│  Attacking, Shooting,      │  annulation coopérative par handle, file par perso
│  Interacting, UsingItem,   │  (plus de StopAllCoroutines global)
│  Talking, Reloading, Dead  │
└────────────┬───────────────┘
             │ délègue le « comment marcher »
┌────────────▼───────────────┐
│ CharacterAgent (AStar)     │  inchangé : pathfinding, RVO, obstacles, reach distance
└────────────────────────────┘
```

### 2.1 `GameFlow` — la phase de jeu (remplace la logique de `GameTurnManager`)

États : `Loading`, `RealTime`, `PlayerTurn`, `EnemyTurn`, `GameOver`. Transitions pilotées par événements, pas par coroutines géantes :

| Événement | Transition |
|---|---|
| scène chargée | `Loading → RealTime` |
| ennemi détecte un PJ (real time) | `RealTime → EnemyTurn` (ou `PlayerTurn` si PJ a frappé le 1ᵉʳ — règle `nextFirstTurnIsPlayer`) |
| plus aucun ennemi détecté | `*Turn → RealTime` |
| PJ termine son tour / plus d'actions | `PlayerTurn → EnemyTurn` |
| tous les ennemis morts/hors combat | `EnemyTurn → RealTime` |
| tout le groupe mort | `* → GameOver` |

Règles par phase, dans un composant `TurnRules` (data, pas `if` dispersés) :

- **RealTime** : move points non consommés, actions « gratuites » avec cooldown (`ClearActions` après délai), IA ticks toutes les `realTimeTicks`, tous les FSM actifs.
- **CombatTurnBased** : initiative ordonnée (faction + `GetLastTimeDetectedInterval` + nom — le tri corrigé en P0), un seul acteur à la fois (`PlayerTurn` = PJ sélectionné, `EnemyTurn` = PNJ un par un), move points et actions consommés, dé relancé en début/fin de tour, **seul le FSM du personnage actif accepte des commandes** (les autres passent en `WaitTurn`).

Le « tour » devient : `await` sur événements + `await fsm.WaitUntilIdle()` (async/await C# natif, plus de `WaitRoutines` en `yield return null`).

### 2.2 `CharacterStateMachine` — FSM par personnage (remplace `CharacterRoutines`)

```csharp
public class CharacterStateMachine : MonoBehaviour
{
    public CharacterFSMState CurrentState { get; private set; }
    public bool IsBusy => CurrentState != null && CurrentState.IsRunning;
    public event Action<CharacterFSMState> onStateChanged;
    public event Action<CharacterCommand> onCommandCompleted;

    public void Enqueue(CharacterCommand cmd);      // file d'attente par perso
    public void InterruptWith(CharacterCommand cmd);// remplace la commande en cours (nouveau clic)
    public void StopCurrent();                      // annulation coopérative (handle propre, pas StopAllCoroutines)
    public Task WaitUntilIdle();                    // awaitable par le GameFlow / le Brain
}
```

États = classes `CharacterFSMState` (Enter / Tick / Exit + `IEnumerator Run()`) :

`IdleState`, `WaitTurnState` (phase combat, pas le tour du perso), `FollowState`, `MoveState`,
`AttackState` (mélée + `ShootState` pour distance), `InteractState`, `UseItemState` (on target / at position),
`TalkState`, `GiveItemState`, `DropItemState`, `ReloadState`, `UseActionState` (Run/Defend/Riposte), `LookState`, `DeadState`.

### 2.3 Commandes = intentions (mapping 1:1 avec l'API actuelle)

| Aujourd'hui (`CharacterRoutines`) | Demain (commande) |
|---|---|
| `AssignMoveToDestination(pos, reach, raycast)` | `MoveCommand{destination, reachDistance, raycastForDestructible}` |
| `AssignMoveToWaypoint(wp, onComplete)` | `MoveCommand{waypoint, onComplete}` |
| `AssignMoveAndAttack(target, losCheck, useAction)` | `MoveAttackCommand{target, losCheck, useAction}` (MoveState puis AttackState) |
| `AssignPerformAttack(target, useAction)` / `AssignShootAt(pos)` | `AttackCommand{target}` / `ShootCommand{position}` |
| `AssignInteract(prop)` / `AssignInteractAtWaypoint` | `InteractCommand{prop, waypoint?}` |
| `AssignUseItemOn(item, target)` / `AssignUseItemAt(item, pos)` | `UseItemCommand{item, target|position}` |
| `AssignTalk(npc)` | `TalkCommand{npc}` |
| `AssignGiveItem` / `AssignDropItem` | `GiveItemCommand` / `DropItemCommand` |
| `AssignReloadWeapon(weapon, ammo)` | `ReloadCommand{weapon, ammo}` |
| `AssignUseAction(Run/Defend/Riposte)` | `UseActionCommand{action}` |
| `AssignLookPosition(pos)` | `LookCommand{position}` |
| `AssignFollows(leader)` / `Leader_Assign*` | `FollowCommand{leader}` + commande de groupe dans `GameFlow` |
| `StopAllRoutines()` | `StopCurrent()` |

Avantages : un call site (`GameInput` clic, `CharacterBrain` décision) pousse une **intention** ; la FSM décide
si elle est légale selon la phase (`TurnRules`) et l'exécute. Le mode temps réel / tour par tour n'influe plus
sur le déroulement des actions, seulement sur **qui peut agir et à quel coût**.

### 2.4 Ce qui reste tel quel

- `CharacterAgent` (AStar/RVO, obstacles, `AssignDestination`, reach distance) : backend d'exécution des déplacements, utilisé par `MoveState`.
- `CharacterBrain` : décide, mais au lieu de `while (Routines.AnyActive()) yield return null;` → `await fsm.WaitUntilIdle()`.
- `DicePool` + karma (à sortir de l'UI, cf. audit P1.3) : les états de combat déclenchent les jets via événements.

## 3. Plan de migration (incrémental, testable en play à chaque étape)

1. **P1.1 d'abord** : namespaces + asmdefs (sinon pas de tests) — cf. `docs/REFACTOR_AUDIT.md`.
2. **Étape 1 — façade** : ajouter `CharacterStateMachine` + `CharacterCommand` à côté de `CharacterRoutines`.
   Chaque `Assign*` devient `fsm.Enqueue(new …Command(…))`. Aucun call site ne change. Comportement identique.
3. **Étape 2 — un état à la fois** : déplacer le corps de chaque routine dans sa classe d'état
   (Move, Attack, Interact, UseItem, Talk, Reload, Follow…). `CharacterRoutines` devient une façade vide.
4. **Étape 3 — GameFlow** : extraire la logique de phases de `GameTurnManager` dans `GameFlow` (états ci-dessus),
   remplacer `RealTimeCoroutine`/`TurnBasedCoroutine`/`WaitRoutines` par des transitions + `await WaitUntilIdle()`.
   Le chargement de scènes reste dans `GameTurnManager` (allégé).
5. **Étape 4 — cleanup** : supprimer `CharacterRoutines`, la file statique `activeInstances`, les `while (AnyActive()) yield return null;`
   → `await fsm.WaitUntilIdle()` / `GameFlow.AnyCharacterBusy`.
6. **Étape 5 — tests** : FSM de perso (transitions, interrupt, WaitTurn) et GameFlow (détection → combat → fin de combat) en NUnit.

## 4. Points de vigilance / risques

- **Sémantique de file** : aujourd'hui `activeInstances` sérialise **tous** les personnages globalement (même en temps réel).
  Cible : en `RealTime`, les FSM tournent en parallèle (plus naturel) ; en `CombatTurnBased`, un seul acteur à la fois.
  → à valider en play (comportement deliberate change, documenté).
- **Annulation** : `StopAllCoroutines()` tuait tout (y compris `_WaitComplete`). La FSM ne tue que sa propre coroutine
  courante (handle stocké) + notifie l'état (`Exit`) → cleanup propre (ex. `agent.StopMovement()`).
- **Timeouts** : garder `SearchPathTimeout` & co, mais centralisés dans un `StateTimeout` par état (Enter enregistre le début).
- **Sauvegarde** : comme aujourd'hui, on ne sauvegarde pas une action en cours (les routines ne le sont pas) ; la FSM reprendra à `Idle`.
- **Dice/karma** : inchangé en attendant P1.3 (KarmaSystem) ; les états combat appellent `RollDice()` via un event bus.
- **Ne pas tout réécrire d'un coup** : l'étape 1 (façade) est safe et réversible ; on valide état par état.

## 5. Résultat attendu

- `CharacterRoutines` (1 282 lignes de coroutines) → ~10 petites classes d'état + FSM (~200 lignes) + commandes (~150 lignes).
- `GameTurnManager` (872 lignes) → `GameFlow` (~250 lignes, transitions explicites) + chargement de scènes séparé.
- Le passage temps réel ⇄ tour par tour devient un **changement d'état global** avec des règles par phase,
  au lieu de `if (IsTurnBasedMode())` cachés dans chaque routine.
- Testable unitairement, et le cerveau IA devient lisible : décider → pousser des commandes → attendre la fin.

## 6. Étape 1 réalisée (façade, comportement identique)

- Nouveaux fichiers : `CharacterStateMachine.cs` (FSM par perso : `Assign(cmd)`, `StopAll()`,
  `WaitUntilIdle()`, `IsBusy`, `CurrentCommand`, events `onCommandStarted/Stopped`) et
  `CharacterCommand.cs` (vocabulaire de commandes : `MoveAndAttackCommand`, `ShootAtCommand`,
  `PerformAttackCommand`, `InteractCommand`, `InteractAtWaypointCommand`, `MoveToDestinationCommand`,
  `MoveToWaypointCommand`, `UseActionCommand`, `LookCommand`, `TalkCommand`, `UseItemOnCommand`,
  `UseItemAtCommand`, `GiveItemCommand`, `DropItemCommand`, `ReloadCommand`).
- `CharacterRoutines` devient une façade : chaque `Assign*` construit la commande équivalente et
  appelle `fsm.Assign(...)` ; `StopAllRoutines()` → `fsm.StopAll()`. **Aucun call site modifié**
  (GameInput, CharacterBrain, GameTurnManager inchangés, `activeInstances`/`AnyActiveRoutines()` conservés).
- Sémantique préservée : commande trackée = stoppe la commande en cours + enregistrée dans
  `activeInstances` ; `Talk`/`UseItemOn`/`UseItemAt` restent « fire and forget » (`ReplaceCurrent=false`).
- Les routines historiques passent en `internal` (appelées par les commandes) ; `StartNewRoutine`/
  `_WaitComplete` supprimés. Les classes d'état (`CharacterFSMState`) arrivent à l'étape 2.

## 7. Étape 2 commencée (états réels) — commit voir branche

- `CharacterFSMState` (base : `Enter/Run/Exit`, `Name`, `IsRunning`, accès `fsm`/`routines`/`self`) +
  `LegacyRoutineState` (encapsule une routine historique tant qu'elle n'est pas migrée).
- `CharacterStateMachine` : `CurrentState` (champ `currentStateName` sérialisé pour l'inspecteur),
  `Assign(cmd)` → `cmd.CreateState(this)` → `RunState` (Enter → Run → Exit, tracking `activeInstances` inchangé).
- `CharacterCommand.CreateState(fsm)` par défaut = `LegacyRoutineState` → **toutes les commandes non migrées gardent leur comportement exact**.
- Premières migrations réelles : `MoveState` (port de `WaitCharacterMoved`), `LookState`, `UseActionState` ;
  `MoveToDestinationCommand`/`LookCommand`/`UseActionCommand` les utilisent via `CreateState`.
- Accès ouverts dans `CharacterRoutines` : consts en `internal`, `Self`, `debugTimeout`, `WaitCharacterRaycastForDestructible`.
- Reste à migrer (étape 2 suite) : Attack/Shoot, Interact, UseItem, Talk, Give/Drop, Reload, Follow, MoveToWaypoint.

## 8. Étape 2 suite : Attack/Shoot/Interact/UseItem migrés en états

- Nouveaux états : `MoveAttackState`, `AttackState`, `ShootState` (AttackStates.cs),
  `InteractState` (avec sous-flux waypoint/position), `UseItemState` (on target / at position).
- `MoveState` prend désormais `losCheck`/`target` optionnels ; la routine legacy
  `WaitCharacterMoved` est un wrapper vers `MoveState` (plus de duplication).
- Les routines migrées de `CharacterRoutines` deviennent des wrappers 1-ligne vers l'état
  (les helpers profonds restent en `internal` : `ProcessHit`, `ProcessLastShootResults`,
  `YieldWeaponSwitch`, `WaitCharacterMovedToTarget`, `WaitForNavigation`, `LOSCheck`…).
- Chemin fire-and-forget (Talk/UseItem*) passe aussi par des états (`RunUntracked`), sans tracking.
- `CharacterRoutines` : 1282 → ~800 lignes (et ce n'est que le début).
- Reste à migrer : Talk, GiveItem, DropItem, Reload, MoveToWaypoint (+ `WaitCharacterMovedToTarget`).

## 9. Étape 2 terminée : toutes les commandes migrées en états

- Nouveaux états : `MoveToTargetState`, `MoveToWaypointState` (MovementStates.cs),
  `TalkState`, `GiveItemState`, `DropItemState`, `ReloadState` (MiscStates.cs).
- **Les 15 commandes ont toutes un `CreateState`** → `LegacyRoutineState` n'est plus utilisé par aucune commande (conservé comme fallback).
- `CharacterRoutines` : 1282 → ~540 lignes, et ce ne sont plus que des wrappers 1-ligne + helpers internes + la façade `Assign*`.
- Prochaine étape (3) : `GameFlow` — extraire la machine de phases (RealTime ⇄ PlayerTurn/EnemyTurn) de `GameTurnManager`, remplacer les coroutines `RealTimeCoroutine`/`TurnBasedCoroutine`/`WaitRoutines` par des transitions + `await fsm.WaitUntilIdle()`.

## 10. Étape 3a : GameFlow (phase globale explicite) + TurnRules + WaitIdle

- **`GameFlow`** (`GamePhase`: `Loading / RealTime / CombatPlayerTurn / CombatEnemyTurn / GameOver`,
  `EnterPhase` + event `onPhaseChanged`) possédé par `GameTurnManager` (`Instance.Flow`).
  `GameTurnManager` route tous ses changements de mode existants via `SetTurnMode(turnBased, player)`
  → la phase est désormais explicite et observable (les anciens bool `turnBasedMode`/`playerTurn` restent,
  behavior identique).
- **`TurnRules`** : centralise les règles par phase — `ConsumeMovement(character, delta)` (move points
  consommés seulement en combat) utilisé par `MoveState`/`MoveToTargetState` à la place des
  `if (GameTurnManager.Instance.IsTurnBasedMode())` inline.
- **`CharacterStateMachine.WaitUntilIdleRoutine()`** + `CharacterRoutines.WaitIdle()` / `WaitAllIdle()` ;
  le `CharacterBrain` n'a plus de `do yield return null; while (AnyActive());` (sauf les 2 boucles
  patrol/wander qui ont une vraie logique interne).
- Étape 3b (suite) : remplacer les coroutines `RealTimeCoroutine`/`TurnBasedCoroutine`/`WaitRoutines`
  du GTM par des transitions `GameFlow` + `await fsm.WaitUntilIdle()`.

## 11. Étape 3b : GameFlow source de vérité unique

- `turnBasedMode` / `playerTurn` ne sont plus des champs mais des **propriétés adossées à `Flow`**
  (`Flow.IsCombat` / `Flow.Phase == CombatPlayerTurn`) ; `SetTurnMode` ne fait plus que `Flow.EnterPhase(...)`.
- `MainCoroutine` dispatche sur `Flow.IsCombat` (RealTime vs TurnBased) ; les boucles internes lisent
  `Flow.IsCombat` / `Flow.Phase` au lieu des booléens.
- Nouvelle commande console `debug_flow 1` pour logger les transitions `[GameFlow] X -> Y`.
- Comportement identique ; prochaine étape 3c : remplacer les coroutines restantes du GTM
  (attentes caméra/tours) par des `await` sur `fsm.WaitUntilIdle()` / timers.

## 12. Étape 3c : boucles de phase du GTM en async (GameFlow-driven)

- **Nouveau `AsyncWait`** (`Assets/_Game_/Scripts/Core/AsyncWait.cs`) : petites aides `async Task`
  qui remplacent les `yield return` des boucles de pilotage :
  - `AsyncWait.Seconds(n)` = `yield return new WaitForSeconds(n)` (timer scalé via `Time.time`) ;
  - `AsyncWait.DoWhile(cond)` = `do { yield return null; } while (cond)` (attend ≥ 1 frame) ;
  - `AsyncWait.While(cond)` / `AsyncWait.Until(cond)` pour les conditions arbitraires.
  Les continuations reviennent sur le thread principal à chaque `await Task.Yield()`
  (SynchronizationContext Unity).
- **`GameTurnManager`** :
  - `TurnBasedCoroutine()` → **`TurnBasedLoopAsync()`** (`async Task`), `RealTimeCoroutine()` →
    **`RealTimeLoopAsync()`** ; traduction mécanique 1:1 (`WaitForSeconds` → `AsyncWait.Seconds`,
    spins `do/while` → `AsyncWait.DoWhile`, `yield break` → `return`).
  - `WaitRoutines()`/`YieldRoutines()` → **`WaitRoutinesAsync()`** : attend désormais les FSM
    elles-mêmes via `await Task.WhenAll(activeRoutines.Select(r => r.Fsm.WaitUntilIdle()))`
    au lieu de scruter `AnyActiveRoutines()` frame par frame (+ `waitTime` inchangé).
  - `WaitNavigationDirty()` (coroutine) → **`WaitNavigationDirtyAsync()`** dans les boucles async ;
    la version coroutine est conservée pour les coroutines de chargement (`LoadLevel`/`Start`/`LoadGame`).
  - `MainCoroutine()` reste la coroutine d'entrée Unity mais devient un **pont async** : elle lit
    `Flow.IsCombat`, lance la boucle async de la phase courante et l'attend frame par frame
    (`while (!task.IsCompleted) yield return null;`), en loggant les exceptions (`IsFaulted`).
- Comportement identique ; le pilotage du mode de jeu est maintenant entièrement piloté par
  `GameFlow` (dispatch) + `await` (attentes), sans coroutines imbriquées dans les phases.
