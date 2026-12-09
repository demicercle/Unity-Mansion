using System;
using System.Collections.Generic;
using System.Collections;
using System.Linq;
using System.Threading.Tasks;
using Task = System.Threading.Tasks.Task; // alias anti-ambiguïté
using Pathfinding;
using UnityEngine;
using UnityEngine.SceneManagement;


[DefaultExecutionOrder(-100)] // make sure Instance is set before other scripts Awake/OnEnable
public class GameTurnManager : MonoBehaviour
{
	private static GameTurnManager _instance;
	public static GameTurnManager Instance => _instance;

	public GameFlow Flow { get; private set; }
	
	public static int debugMode { get; set; }

	public static int LevelIndex { get; set; }

	public event System.Action<bool> onLoadingGame, onPlayerChanged, onTurnBasedChanged;
	public event System.Action onSceneLoaded, onTurnStarted, onTurnEnded, onGameOver;
	
	[Header("Camera")]
	[SerializeField] [Range(0f,1f)] private float cameraStartZoom = .5f;
	[SerializeField] private bool focusWhenCharacterUseAction = true;
//	[SerializeField] private bool focusWhenCharacterMoves = true;
	[Space]
	[Header("Game Rules")]
	[SerializeField] private bool rollDiceWhenTurnStarts = true;
	[SerializeField] private bool rollDiceWhenTurnEnds = true;
	[SerializeField] private bool forceEnemyDetectParty = true;
	[SerializeField] private bool forceNeutralDetectEnemies = true;
	[Space]
	[Header("Timings")]
	[SerializeField] [Range(0.3f,3f)] private float realTimeTicks = 0.5f;
	[SerializeField] [Min(0.1f)] private float postLoadSceneDuration = 1.0f;
	[SerializeField] [Min(0.1f)] private float postLoadSaveDuration = 1.0f;
	[SerializeField] [Min(0.1f)] private float turnChangedSeconds = 3.0f;
	[SerializeField] [Min(0.1f)]  private  float focusCharacterSeconds = 1.5f;
	[SerializeField] [Min(0.1f)] private  float noActionsSeconds = 3.0f;
	[Space]
	[Header("Init")] 
	[SerializeField] private GameObject[] startupObjects = Array.Empty<GameObject>();

	public bool IsTurnBasedMode() => turnBasedMode;

	private void SetTurnMode(bool turnBased, bool player)
	{
		Flow.EnterPhase(!turnBased ? GamePhase.RealTime : player ? GamePhase.CombatPlayerTurn : GamePhase.CombatEnemyTurn);
	}

	public bool PlayerCanSave() => !IsTurnBasedMode();
	
	public bool IsPlayerTurn() => playerTurn || !turnBasedMode;

	public bool AnyActiveRoutinesPlaying() => CharacterRoutines.AnyActiveRoutines();

	private readonly Queue<PendingAction> pendingActions = new Queue<PendingAction>();
	private bool resolvingPendingAction;

	public bool HasPendingActions => pendingActions.Count > 0;

	/// <summary>Ajoute une action de combat à la pile ; elle sera résolue une à une par PendingActionsResolver.</summary>
	public void EnqueueAction(PendingAction action)
	{
		if (action == null || !action.attacker)
			return;

		foreach (var pending in pendingActions) // évite les doublons (même attaquant + même cible + même type)
		{
			if (pending.attacker == action.attacker && pending.type == action.type && pending.target == action.target)
				return;
		}

		pendingActions.Enqueue(action);
		if (debugMode > 0) Debug.Log(this + " EnqueueAction " + action + " (count=" + pendingActions.Count + ")");
	}

	/// <summary>Coroutine d'attente de vidage de la pile d'actions (pour les coroutines type CharacterBrain).</summary>
	public IEnumerator WaitPendingActions()
	{
		while (pendingActions.Count > 0)
			yield return null;
	}

	public bool PlayerCanEndTurn() => !AnyActiveRoutinesPlaying() && !HasPendingActions && IsPlayerTurn();
	
	public bool PlayerShouldEndTurn() => PlayerCanEndTurn() 
	                               && !partyCharacters.Any(pc => !pc.IsDead() && pc.HasActions());
	
	public bool SelectedCharacterCanUseAction(CharacterAction action) =>
		!CharacterRoutines.AnyActiveRoutines() && !HasPendingActions && IsPlayerTurn()
		                                       && CharacterSelection.TryGetSelectedCharacter(out var selectedCharacter)
		                                       && selectedCharacter.CanUseAction(action);

	public bool SelectedCharacterIsControllable() => IsPlayerTurn() 
	                                                 && CharacterSelection.TryGetSelectedCharacter(out var selectedCharacter) 
	                                                 && selectedCharacter.IsCurrentTurn()
	                                                 && selectedCharacter.IsControllableByPlayer();
	
	public int GetCurrentTurn() => currentTurn;

	public bool IsLoading() => isLoading;

	public void TryEndPlayerTurn(bool checkShouldEnd)
	{
		if (!IsTurnBasedMode()) 
			return;
		
		if (IsPlayerTurn())
		{
			if (!checkShouldEnd || PlayerShouldEndTurn())
			{
				if(debugMode > 0) Debug.Log(this + " TryEndTurn");
				EndTurn();
			}
			else
			{
				if(debugMode > 0) Debug.Log(this + " TrySelectNext");
				CharacterSelection.SelectNextCharacter(true);
			}
		}
		else
		{
			if(debugMode > 0) Debug.Log(this + " TryEndPlayerTurn failed: not in player turn");
		}
	}

	public CharacterEntity[] GetLevelCharacters() => levelCharacters.ToArray();

	public void SetWaitTime(float newTime)
	{
		waitTime = newTime;
	}

	public bool IsWaiting()
	{
		if (waitTime != 0f)
			return true;

		if (IsTurnBasedMode())
			return !IsPlayerTurn() || AnyActiveRoutinesPlaying() || HasPendingActions;

		return HasPendingActions;
	}

	public Coroutine PartyTravel(int levelIndex, int playerStartIndex, bool saveToFile)
	{
		Debug.Log(this + " PartyTravel " + levelIndex + " " + playerStartIndex + " saveToFile=" + saveToFile);
		return StartCoroutine(LoadLevel(levelIndex, playerStartIndex, saveToFile));
	}
	
	#region PRIVATE
	private CameraPivot cameraPivot => CameraPivot.Instance;
	private CharacterEntity[] partyCharacters => CharacterEntity.GetPartyCharacters();
	
	private CharacterEntity[] levelCharacters = Array.Empty<CharacterEntity>();
	private Coroutine mainCoroutine;
	private CharacterEntity currentAICharacter;
	private CharacterEntity focusCharacter;
	private LevelData currentLevelData;
	private LevelComponent currentLevelComponent;
	private int currentTurn;
	private bool playerTurn => Flow.Phase == GamePhase.CombatPlayerTurn;
	private bool isLoading;
	private bool turnBasedMode => Flow.IsCombat;
	private bool leaveTurnBased;
	private bool nextFirstTurnIsPlayer;
	private float waitTime;
	
	private void Awake()
	{
		_instance = this;
		Flow = new GameFlow();
		Debug.Log(this + " Awake");

		Utils.GetOrAddComponent<NavmeshRebuilder>(gameObject); // "isMainInstance"

		CharacterDetection.onAnyCharacterDetectionChanged += OnAnyDetectionChanged;
		CharacterEntity.onAnyCharacterDamaged += OnAnyCharacterDamaged;
		CharacterEntity.onAnyCharacterUsesAction += OnAnyCharacterUsedAction;
		CharacterEntity.onAnyCharacterDead += OnAnyCharacterDead;
		CharacterEntity.onAnyCharacterMoved += OnAnyCharacterMoved;
		RoomTrigger.onChanged += OnRoomChanged;

		StartCoroutine(PendingActionsResolver());
	}

	private void OnDestroy()
	{
		CharacterDetection.onAnyCharacterDetectionChanged -= OnAnyDetectionChanged;
		CharacterEntity.onAnyCharacterDamaged -= OnAnyCharacterDamaged;
		CharacterEntity.onAnyCharacterUsesAction -= OnAnyCharacterUsedAction;
		CharacterEntity.onAnyCharacterDead -= OnAnyCharacterDead;
		CharacterEntity.onAnyCharacterMoved -= OnAnyCharacterMoved;
		RoomTrigger.onChanged -= OnRoomChanged;
	}

	private IEnumerator LoadLevel(int levelIndex, int playerStartIndex, bool saveToFile)
	{
		if(debugMode > 0) Debug.Log(this + " LoadLevel " + levelIndex + " " + playerStartIndex + " saveToFile=" + saveToFile);
		
		if (mainCoroutine != null) StopCoroutine(mainCoroutine);
		onLoadingGame?.Invoke(true);
		isLoading = true;
		yield return FadeScreen.FadeIn();
		DisableAudio(true);

		foreach (var levelCharacter in levelCharacters)
		{
			levelCharacter.StopAgent();
		}

		foreach (var partyChar in partyCharacters)
		{
			partyChar.StopAgent();
			partyChar.gameObject.SetActive(false);
		}
		
		var levelData = LevelData.GetLevel(levelIndex);
		yield return StartCoroutine(LoadLevel(levelData, saveToFile));

		yield return WaitNavigationDirty();
		yield return null;

		foreach (var partyChar in partyCharacters)
		{
			partyChar.gameObject.SetActive(true);
		}
		
		var playerStart = PlayerStart.GetPlayerStart(playerStartIndex);
		playerStart.TeleportParty();
		cameraPivot.Focus(playerStart.GetFocusPosition());
		cameraPivot.SetRotation(playerStart.GetFocusRotation());
		yield return null;
		
		isLoading = false;
		onLoadingGame?.Invoke(false);
		onSceneLoaded?.Invoke();
		
		DisableAudio(false);
		FadeScreen.FadeOut();
		mainCoroutine = StartCoroutine(MainCoroutine());
	}

	private IEnumerator LoadLevel(LevelData newLevel, bool saveToFile)
	{
		if(debugMode > 0) Debug.Log(this + " LoadLevel " + newLevel + " saveToFile=" + saveToFile);

		if (currentLevelData && currentLevelData != newLevel)
		{
			yield return StartCoroutine(SaveGame(saveToFile));
			
			foreach (var sceneToUnload in currentLevelData.scenesToLoad)
			{
				if (!newLevel.scenesToLoad.Contains(sceneToUnload) && SceneManager.GetSceneByName(sceneToUnload).isLoaded)
				{
					if(debugMode > 0) Debug.Log(this + " UnloadSceneAsync " + sceneToUnload);
					yield return SceneManager.UnloadSceneAsync(sceneToUnload);
				}
			}
		}

		currentLevelData = newLevel;
		
		if (currentLevelData)
		{
			LevelIndex = currentLevelData.levelIndex;
			
			foreach (var sceneToLoad in currentLevelData.scenesToLoad)
			{
				if (!SceneManager.GetSceneByName(sceneToLoad).isLoaded)
				{
					if(debugMode > 0) Debug.Log(this + " LoadSceneAsync " + sceneToLoad);
					yield return SceneManager.LoadSceneAsync(sceneToLoad, LoadSceneMode.Additive);
				}
			}
			
			NavmeshRebuilder.SetNavigationDirty();
			do yield return null;
			while (NavmeshRebuilder.IsNavigationDirty());
		
			RoomTrigger.activeRooms.ForEach(r => r.Refresh());
			yield return null;
			
			currentLevelComponent = Utils.FindFirstObject<LevelComponent>();
			currentLevelComponent.UpdateBounds();
		
			levelCharacters = CharacterEntity.AllCharacters
				.OrderBy(c => c.transform.GetSiblingIndex())
				.ToArray();
		
			if(debugMode > 0) Debug.Log(this + " init level " + LevelIndex + " levelComponent=" + currentLevelComponent + " levelData=" + currentLevelData + " ; found levelCharacters=" + levelCharacters.Length);
		
			foreach (var character in levelCharacters)
			{
				character.Spawn();
			}
		
			currentLevelComponent.Init(levelCharacters);

			if (partyCharacters.Length == 0)
			{
				yield return StartCoroutine(SpawnParty());
			}
			
			yield return StartCoroutine(LoadGame());
		}
	}

	private IEnumerator Start()
	{
		foreach (var go in startupObjects)
		{
			Debug.Log(this + " Instantiate startupObjects " + go);
			Instantiate(go);
		}
		
		isLoading = true;
		Debug.Log(this + " first loading...");
		onLoadingGame?.Invoke(true);
		
		DisableAudio(true);
		FadeScreen.FadeIn(true);

		currentLevelComponent = Utils.FindFirstObject<LevelComponent>();
		if (currentLevelComponent)
		{
			currentLevelData = currentLevelComponent.GetLevelData();
			yield return StartCoroutine(LoadLevel(currentLevelData, false));
		}
		else
		{
			yield return StartCoroutine(LoadLevel(LevelData.GetLevel(LevelIndex), false));
		}
		
		do // ensure that everything is properly loaded
		{
			do
			{
				yield return null;
			} while (SceneLoader.AnyInstanceActive);

			yield return new WaitForSeconds(postLoadSceneDuration);
		} while (SceneLoader.AnyInstanceActive);
		
		yield return WaitNavigationDirty();
		
		Debug.Log("loading complete");
		isLoading = false;
		yield return null; // for graph events to init
		
		onLoadingGame?.Invoke(false);
		onSceneLoaded?.Invoke();
		
		DisableAudio(false);
		FadeScreen.FadeOut();
		
		mainCoroutine = StartCoroutine(MainCoroutine());
	}

	private IEnumerator SaveGame(bool saveToFile)
	{
		if(debugMode > 0) Debug.Log(this + " SaveGame saveToFile=" + saveToFile);
		
		GameSave.Current.SaveGame(saveToFile);
		yield return new WaitForSeconds(1.0f);
	}

	private IEnumerator LoadGame()
	{
		if(debugMode > 0) Debug.Log(this + " LoadGame");
		
		GameSave.Current.LoadGame();
		
		yield return new WaitForSeconds(1.0f);
		
		yield return WaitNavigationDirty();
		
		yield return new WaitForSeconds(postLoadSaveDuration);
	}

	private IEnumerator MainCoroutine()
	{
		if(debugMode > 0) Debug.Log(this + " starts MainCoroutine (pont async)");
		
		while (true)
		{
			// Pilotage par GameFlow : chaque itération lance la boucle async de la phase
			// courante, puis l'attend frame par frame (remplace StartCoroutine(TurnBasedCoroutine/RealTimeCoroutine)).
			Task phaseTask = null;
			try
			{
				phaseTask = Flow.IsCombat ? TurnBasedLoopAsync() : RealTimeLoopAsync();
			}
			catch (System.Exception e) // exception levée avant le premier await (pas de yield dans un catch)
			{
				Debug.LogException(e);
			}
			
			if (phaseTask != null)
			{
				while (!phaseTask.IsCompleted)
					yield return null;
				
				if (phaseTask.IsFaulted)
					Debug.LogException(phaseTask.Exception);
			}
			
			yield return null; // safety for loop
		}
	}
	
	
	private Coroutine DisableAudio(bool disabled)
	{
		return StartCoroutine(DoAudioTween(disabled ? 0f : 1f));
	}

	private IEnumerator DoAudioTween(float targetValue)
	{
		if (targetValue <= 0f)
		{
			AudioListener.volume = 0f;
			yield break;
		}

		while (AudioListener.volume < targetValue)
		{
			AudioListener.volume = Mathf.MoveTowards(AudioListener.volume, targetValue, Time.deltaTime);
			yield return null;
		}
	}

	private IEnumerator SpawnParty()
	{
		var playerStart = PlayerStart.GetPlayerStarts().FirstOrDefault();
		if(debugMode > 0) Debug.Log(this + " SpawnParty playerStart=" + playerStart);
		cameraPivot.Focus(playerStart.GetFocusPosition());
		cameraPivot.SetRotation(playerStart.GetFocusRotation()); 
		yield return StartCoroutine(playerStart.SpawnParty());
	}

	private async Task TurnBasedLoopAsync()
	{
		if(debugMode > 0) Debug.Log(this + " Enters TurnBasedLoopAsync");
		onTurnBasedChanged?.Invoke(true);
		
		currentTurn = 0;
		
		while (Flow.IsCombat)
		{
			if (currentTurn == 0) // it is the first turn
			{
				FirstTurn();

				if (focusCharacter)
				{
					cameraPivot.Focus(focusCharacter);
					focusCharacter = null;
					
					await AsyncWait.Seconds(focusCharacterSeconds);
				}
				
				await AsyncWait.DoWhile(() => levelCharacters.Any(c => c.TryGetAnimation(out var anim) && anim.IsSwitchingWeapons));
			}
			else // it is NOT the first turn
			{
				NewTurn();
				
				await WaitRoutinesAsync();
				await WaitNavigationDirtyAsync();
			}

			if (IsPlayerTurn())
			{
				if(!CharacterSelection.TryGetSelectedCharacter(out var _))
					SelectBestPlayerCharacter();
				
				if(CharacterSelection.TryGetSelectedCharacter(out var selectedCharacter))
					cameraPivot.Focus(selectedCharacter);
				
				await AsyncWait.Seconds(focusCharacterSeconds); 
				
				while (IsPlayerTurn())
				{
					if (Flow.IsCombat && ShouldExitTurnBased())
					{
						SetTurnMode(false, playerTurn);
						if(debugMode > 0) Debug.Log(this + " Switch To RealTime");
						return;
					}
					
					await WaitRoutinesAsync();
					await WaitNavigationDirtyAsync();
				}

				CharacterSelection.SelectCharacter(null);
				await AsyncWait.Seconds(turnChangedSeconds);
			}
			
			await WaitNavigationDirtyAsync();
			
			foreach (var otherCharacter in levelCharacters)
			{
				if (otherCharacter.InParty()) continue;
				if (otherCharacter.IsDead()) continue;
				if (!otherCharacter.IsCharacterRevealed()) continue;
				
				await WaitRoutinesAsync(); // for possible scripts
				
				currentAICharacter = otherCharacter;
				
				otherCharacter.Rest(); // rest not player character
				
				cameraPivot.StartFollow(otherCharacter.transform);
				await AsyncWait.Seconds(focusCharacterSeconds);

				if (!otherCharacter.TryGetComponent(out CharacterBrain otherBrain))
				{
					Debug.LogWarning(otherCharacter + " has no brain");
					await AsyncWait.Seconds(noActionsSeconds);
					continue;
				}
				
				await WaitNavigationDirtyAsync();
				
				if(debugMode > 0) Debug.Log(this + " start think " + otherBrain);
				otherBrain.StartThink();
				var thinkTask = otherBrain.WaitUntilDone();
				do
				{
					await Task.Yield();
				} while (!thinkTask.IsCompleted && !otherCharacter.IsDead());
				
				await WaitRoutinesAsync();
				
				await WaitNavigationDirtyAsync();
			}
			
			await AsyncWait.Seconds(turnChangedSeconds);
		}
	}
	
	private async Task RealTimeLoopAsync()
	{
		if(debugMode > 0) Debug.Log(this + " Enters RealTimeLoopAsync");
		onTurnBasedChanged?.Invoke(false);

		currentTurn = 0;
		leaveTurnBased = false;
		onPlayerChanged?.Invoke(true);
		SetTurnMode(false, false);
		
		foreach (var anyChar in levelCharacters)
		{
			if (anyChar.TryGetAnimation(out var anim))
				anim.SwitchWeapons(false);
		}
		
		PartyRest();
		SelectBestPlayerCharacter();
		CameraPivot.Instance.SetZoom(cameraStartZoom);

		do
		{
			foreach (var otherCharacter in levelCharacters.ToArray())
			{
				if (!otherCharacter) break;
				if (otherCharacter.InParty()) continue;
				if (otherCharacter.IsDead()) continue;
				if (otherCharacter.Routines.AnyActive()) continue;
				if (!otherCharacter.TryGetComponent(out CharacterBrain otherBrain)) continue;
				
				if (!otherBrain.IsThinking)
					otherBrain.StartThink();
			}

			await AsyncWait.Seconds(realTimeTicks);
			await WaitRoutinesAsync();

			if (!Flow.IsCombat && (leaveTurnBased || IsAnyEnemyAroundCheck()))
			{
				SetTurnMode(true, playerTurn);
				if(debugMode > 0) Debug.Log(this + " Switch Turn Based Mode");
			}
			
			await WaitNavigationDirtyAsync();
			
		} while (!Flow.IsCombat);
	}
	
	/// <summary>
	/// Dépile et exécute les actions de combat en attente (attaques mêlée / distance) une à une :
	/// une action ne démarre que quand aucune routine de personnage n'est active, et on attend
	/// que la FSM de son attaquant redevienne idle avant de passer à la suivante.
	/// </summary>
	private IEnumerator PendingActionsResolver()
	{
		while (true)
		{
			if (!resolvingPendingAction && pendingActions.Count > 0 && !AnyActiveRoutinesPlaying())
			{
				resolvingPendingAction = true;
				var action = pendingActions.Dequeue();

				if (action.IsValid())
				{
					if (debugMode > 0) Debug.Log(this + " ResolvePendingAction " + action + " (left=" + pendingActions.Count + ")");
					if (focusWhenCharacterUseAction)
						cameraPivot.Focus(action.attacker);
					action.Execute();
					yield return action.attacker.Routines.WaitIdle();
				}
				else if (debugMode > 0) Debug.Log(this + " skip invalid PendingAction " + action);

				resolvingPendingAction = false;
			}

			yield return null;
		}
	}

	/// <summary>
	/// Version async de l'ancien WaitRoutines() : attend que chaque FSM de perso active
	/// redevienne idle ("await fsm.WaitUntilIdle()"), que la pile d'actions soit vide,
	/// plus le waitTime éventuel, frame par frame.
	/// </summary>
	private async Task WaitRoutinesAsync()
	{
		do
		{
			if(debugMode > 1) Debug.Log(this + " WaitRoutines WaitTime=" + waitTime.ToString("N2") + " " + CharacterRoutines.activeInstances.Count + "\n>" + Utils.ArrayStr(CharacterRoutines.activeInstances));

			if (turnBasedMode && CharacterRoutines.AnyActiveRoutines())
				await Task.WhenAll(CharacterRoutines.GetActiveRoutines().Select(r => r.Fsm ? r.Fsm.WaitUntilIdle() : Task.CompletedTask));
			else
				await Task.Yield();

			if (waitTime > 0)
				waitTime = Mathf.Max(waitTime - Time.deltaTime, 0f);
		}
		while ( (turnBasedMode && CharacterRoutines.AnyActiveRoutines()) || pendingActions.Count > 0 || waitTime != 0f);
	}
	
	private Task WaitNavigationDirtyAsync() => AsyncWait.DoWhile(NavmeshRebuilder.IsNavigationDirty);
	
	private Coroutine WaitNavigationDirty()
	{
		return StartCoroutine(DoWaitNavigationDirty());
	}

	private IEnumerator DoWaitNavigationDirty()
	{
		do
		{
			yield return null;
		} while (NavmeshRebuilder.IsNavigationDirty());
	}

	private void OnRoomChanged()
	{
		
	}

	private void EndTurn()
	{
		if(debugMode > 0) Debug.Log(this + " EndTurn playerTurn=" + playerTurn);
		onTurnEnded?.Invoke();
		SetTurnMode(true, false);
		onPlayerChanged?.Invoke(playerTurn); 
		onTurnStarted?.Invoke(); // start other turn
		if(rollDiceWhenTurnEnds) DicePool.RollNewDice();
	}
	
	private void NewTurn()
	{
		if(debugMode > 0) Debug.Log(this + " EndTurn playerTurn=" + playerTurn);
		onTurnEnded?.Invoke();
		PartyRest();
		
		currentTurn += 1;
		SetTurnMode(true, true);
		onTurnStarted?.Invoke();
		if(debugMode > 0) Debug.Log(this + " NewTurn " + currentTurn);
		if(rollDiceWhenTurnStarts) DicePool.RollNewDice();
	}

	private void FirstTurn()
	{
		currentTurn = 1;
		SetTurnMode(true, nextFirstTurnIsPlayer);
		nextFirstTurnIsPlayer = false;
		if(debugMode > 0) Debug.Log(this + " FirstTurn playerTurn=" + playerTurn);

		levelCharacters = levelCharacters
			.OrderBy(character => (int)character.GetCurrentFaction())
			.ThenBy(character => character.TryGetComponent(out CharacterDetection detection) ? detection.GetLastTimeDetectedInterval() : 0f)
			.ThenBy(character => character.name)
			.ToArray();
		
		foreach (var anyCharacter in levelCharacters)
		{
			if (anyCharacter.IsDead())
				continue;
			
			anyCharacter.Routines.StopAllRoutines();
			anyCharacter.StopAgent();
			
			if (anyCharacter.TryGetComponent(out CharacterBrain otherBrain))
				otherBrain.StopThink();

			if (!anyCharacter.IsCharacterRevealed())
				continue;
			
			if (!anyCharacter.InParty())
			{
				if (anyCharacter.IsEnemyToPlayer())
				{
					if (forceEnemyDetectParty)
					{
						if (anyCharacter.TryGetComponent(out CharacterDetection enemyDetection))
						{
							foreach (var partyChar in partyCharacters)
							{
								enemyDetection.SetCharacterDetected(partyChar, true);
							}
						}
					}
				}
				else
				{
					if (forceNeutralDetectEnemies)
					{
						if (anyCharacter.TryGetComponent(out CharacterDetection neutralDetection))
						{
							foreach (var partyChar in partyCharacters)
							{
								if (neutralDetection.IsCharacterDetected(partyChar))
								{
									foreach (var enemyChar in partyChar.GetLivingEnemyCharacters())
									{
										if(enemyChar.TryGetComponent(out CharacterDetection enemyDetection) && enemyDetection.IsCharacterDetected(partyChar))
											neutralDetection.SetCharacterDetected(enemyChar, true);
									}

									break;
								}
							}
						}
					}
				}
			}

			if (anyCharacter.InParty() || anyCharacter.HasDetectedAnyPartyCharacter())
			{
				if (anyCharacter.TryGetAnimation(out var anim))
				{
					anim.SwitchWeapons(true);
				}
			}
		}

		if(debugMode > 0) Debug.Log(this + " FirstTurn: " + playerTurn);
		
		onPlayerChanged?.Invoke(playerTurn);
		onTurnStarted?.Invoke();
	}

	private void SelectBestPlayerCharacter()
	{
		var center = cameraPivot.GetFocusPosition();

		var bestCharacter = partyCharacters
			.Where(pc => !pc.IsDead())
			.OrderBy(pc => Vector3.Distance(pc.GetPosition(), center))
			.FirstOrDefault();
		
		if(debugMode > 0) Debug.Log(this + " SelectBestPlayerCharacter " + bestCharacter);
		CharacterSelection.SelectCharacter(bestCharacter);
	}

	private void PartyRest()
	{
		foreach (var character in partyCharacters)
		{
			character.Rest(debugMode > 1);
		}
	}

	private bool ShouldExitTurnBased()
	{
		return turnBasedMode && !levelCharacters.Any(levelCharacter => !levelCharacter.IsDead()
		                                                              && levelCharacter.IsCharacterRevealed()
		                                                              && levelCharacter.IsEnemyToPlayer()
		                                                              && levelCharacter.HasDetectedAnyPartyCharacter());
	}

	private bool IsAnyEnemyAroundCheck()
	{
		foreach (var enemyCharacter in levelCharacters)
		{
			if (!enemyCharacter.IsEnemyToPlayer()) continue;
			if (!enemyCharacter.IsDead() && enemyCharacter.IsCharacterRevealed())
			{
				foreach (var partyCharacter in partyCharacters)
				{
					if (enemyCharacter.HasDetectedOther(partyCharacter))
					{
						return true;
					}
				}
			}
		}

		return false;
	}

	private void OnAnyCharacterUsedAction(CharacterEntity character, CharacterAction action)
	{
		if (IsTurnBasedMode() && focusWhenCharacterUseAction)
		{
			cameraPivot.Focus(character);
		}
	}

	private void OnAnyCharacterMoved(CharacterEntity character)
	{
		/*if (IsTurnBasedMode() && focusWhenCharacterMoves && !cameraPivot.MovedFromInput() && character == currentAICharacter)
		{
			cameraPivot.Focus(character);
		}*/
	}

	private void OnAnyCharacterDead(CharacterEntity character)
	{
		if (character.InParty())
		{
			foreach (var partyChar in partyCharacters)
			{
				if (!partyChar.IsDead())
					return;
			}
			
			Flow.EnterPhase(GamePhase.GameOver);
			onGameOver?.Invoke();
		}
	}

	private void OnAnyCharacterDamaged(CharacterEntity damaged, DamageInfo dmgInfo, object objectFrom)
	{
		Debug.Log(this + " OnAnyCharacterDamaged " + damaged + " by " + objectFrom + " => " + damaged.IsDead());
		
		if (!turnBasedMode)
		{
			if (damaged.IsEnemyToPlayer())
			{
				if (objectFrom is CharacterEntity && (objectFrom as CharacterEntity).InParty())
				{
					nextFirstTurnIsPlayer = true;
				}
			}
			
		}
		else
		{
			cameraPivot.Focus(damaged);
		}

		if (damaged.IsDead() && damaged.IsEnemyToPlayer() && objectFrom is CharacterEntity &&
		    (objectFrom as CharacterEntity).InParty())
		{
			foreach (var partyChar in partyCharacters)
			{
				partyChar.AddXP(damaged.GetXP(), partyChar == objectFrom as CharacterEntity, true);
			}
		}
	}
	
	private void OnAnyDetectionChanged(CharacterEntity char1, CharacterEntity char2, bool detected)
	{
		if (detected)
		{
			if (!turnBasedMode && !leaveTurnBased) // only if real time
			{
				if (!char1.IsDead() && char1.IsEnemyToPlayer() && char2.IsPlayer())
				{
					focusCharacter = char1;
					leaveTurnBased = true;
					if (debugMode > 0) Debug.Log(this + " OnAnyDetectionChanged " + char1 + " sees " + char2 + " leaveTurnBased");
				}
			}
		}
	}
	#endregion

	[Header("Debug")]
	[SerializeField] private Rect debugGUIRect;
	[SerializeField] private KeyCode speedUpTimeKey;
	private void OnGUI()
	{
		if (Debug.isDebugBuild || Application.isEditor)
		{
			if (Event.current.type == EventType.KeyDown && Event.current.keyCode == speedUpTimeKey)
				Time.timeScale = Mathf.PI;
			else if (Event.current.type == EventType.KeyUp && Event.current.keyCode == speedUpTimeKey)
				Time.timeScale = 1.0f;
		}
		
		if (debugMode > 0)
		{
			if (GameInput.IsConsoleVisible()) return;
			if (isLoading) return;

			GUILayout.BeginArea(Utils.RectScale(debugGUIRect, new Rect(Screen.width,Screen.height,Screen.width,Screen.height)));
			
			GUILayout.BeginVertical("textfield");
			
			GUILayout.Label("GAME TURN MANAGER");
			GUILayout.Label("levelCharacters: " + levelCharacters.Length);
			
			GUILayout.BeginVertical("textfield");
			GUILayout.Label("turnBasedMode: " + turnBasedMode);
			if (turnBasedMode)
			{
				GUILayout.Label("isPlayerTurn: " + playerTurn);
				if (playerTurn) GUILayout.Label("   should end? " + PlayerShouldEndTurn());
			}
			if(IsWaiting()) GUILayout.Label("    wait: " + waitTime.ToString("N2"));
			if(HasPendingActions) GUILayout.Label("    pending actions: " + pendingActions.Count);
			if (turnBasedMode)
			{
				if (CharacterRoutines.AnyActiveRoutines())
				{
					foreach (var routine in CharacterRoutines.GetActiveRoutines())
					{
						GUILayout.Label("    ______" + routine.name);
					}
				}
				
				foreach (var character in levelCharacters)
				{
					var label = character.name;
					
					var isCurrent = (playerTurn && character.InParty()) ||
					                (!playerTurn && currentAICharacter == character);
					
					if (debugMode > 1)
					{
						if (!character.IsCharacterRevealed())
						{
							label += " (HIDDEN)";
							isCurrent = false;
						}
					}
					else
					{
						if (!character.IsCharacterRevealed()) 
							continue;
					}
					
					if (character.IsDead()) label += " (DEAD)";
					else label += " (" + character.GetCurrentHealth().ToString("N2") + ")";
						
					GUILayout.Toggle(isCurrent, label);
				}
			}
			GUILayout.EndVertical();
			
			GUILayout.EndVertical();
			
			GUILayout.EndArea();
		}
	}
	public bool IsCurrentCharacter(CharacterEntity entity) => IsPlayerTurn()
		? CharacterSelection.TryGetSelectedCharacter(out var selected) && selected == entity && selected.IsControllableByPlayer()
		: currentAICharacter == entity;

	public override string ToString() => "<b>GTM</b>";
}