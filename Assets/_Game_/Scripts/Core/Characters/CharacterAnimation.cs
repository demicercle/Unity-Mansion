using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using RPGCharacterAnims.Lookups;
using UnityEngine;
using UnityEngine.Events;
using RPGCharacterAnims.Extensions;
using Unity.VisualScripting;

public class CharacterAnimation : MonoBehaviour
{
	public enum EventType
	{
		Undefined,
		Hit,
		Shoot,
		WeaponSwitch,
		Scream
	}
	
	[System.Serializable]
	public struct Parameters
	{
		[Header("Movement")]
		public string moving;
		public string velocityX;
		public string velocityZ;
		[Header("Actions")]
		public string runTrigger;
		public string attackTrigger;
		[Header("Reactions")]
		public string deathTrigger;
		public string reviveTrigger;
		public string getHitTrigger;
		public string switchOffTrigger;
		public string switchOnTrigger;
		public string instantSwitchTrigger;
		public string detectEnemyTrigger;
		//[Header("RPG Anims")]
		//public string weapon;
		//public string triggerNumber;
		//public string trigger;
	} // TODO: get rid of this
	
	public static int debugMode { get; set; }

#if UNITY_EDITOR
	[ContextMenu("ClearParameters")]
	private void ClearParameters()
	{
		UnityEditor.Undo.RecordObject(this, "ClearParameters");
		parameters = new Parameters();
		Utils.SetDirty(this);
	}
#endif
	
	private static List<CharacterAnimation> activeInstances  = new List<CharacterAnimation>();
	
	[SerializeField] private Animator animator;
	[SerializeField] private RPGAnimationHandler rpgAnimationHandler;
	[SerializeField] [Min(0)] private float switchWeaponExtraTime = 0.5f;
	[SerializeField] [Min(0)] private float waitToRelaxTime = 3.0f;
	[SerializeField] [Min(0)] private float itemUsedTime = 1.2f;
	[Space]
	[SerializeField] private Parameters parameters;
	[SerializeField] private List<EventType> eventTypes = new List<EventType>();
	[Space] 
	//[SerializeField] private bool forceRunning = false;
	[SerializeField] private float velocityScale = 1.0f;
	//[SerializeField] private float minMovePointsToRun = 0.1f;
	[SerializeField] private bool shouldSwitchWeaponWhenDamaged = true;
	[SerializeField] private float reloadAnimDuration = 2.0f;
	[Space]
	[Tooltip("Profil d'animation data-driven. Si null, les champs ci-dessus sont utilisés tels quels (mode legacy).")]
	[SerializeField] private AnimationProfile profile;
	
	public bool IsSwitchingWeapons => isSwitchingWeapons;
	
	public bool IsWaitingEvents => _eventWaiters.Values.Any(l => l.Count > 0);

	public bool HasAnimationEvent(EventType eventType) => eventTypes.Contains(eventType);

	public float GetReloadAnimDuration() => reloadAnimDuration;

	public Coroutine WaitEvent(EventType eventType, float timeout = 6.0f) => StartCoroutine(WaitBridge(WaitEventAsync(eventType, timeout)));
	
	public Coroutine WaitEvents(params EventType[] eventTypes) => StartCoroutine(WaitBridge(WaitEventsAsync(eventTypes)));

	public void InstantSwitchWeapons(bool value, bool force = false) =>
		InstantSwitchWeapons(value ? _selfCharacter.GetCurrentWeapon().rpgWeaponR : Weapon.Relax, force);

	public void InstantSwitchWeapons(Weapon newWeapon, bool force = false)
	{
		if (weaponInHand != newWeapon || force)
		{
			if(debugMode >0 )Debug.Log(this + " InstantSwitchWeapons " + newWeapon);
			
			StopWeaponSwitchRoutine();
			
			TrySetTrigger(parameters.instantSwitchTrigger);
			
			_driver.InstantWeaponSwitch(newWeapon);
			
			weaponInHand = newWeapon;
			UpdateWeaponRenderers();
		}
	}

	public Coroutine SwitchWeapons(bool weaponsReady)
	{
		return SwitchWeapon(weaponsReady ? _selfCharacter.GetCurrentWeapon().rpgWeaponR : Weapon.Relax);
	}

	public Coroutine SwitchWeapon(Weapon newWeapon)
	{
		if (weaponInHand != newWeapon)
		{
			weaponInHand = newWeapon;
			StopWeaponSwitchRoutine();
			_weaponSwitchRoutine = StartCoroutine(DoWeaponSwitch());
			return _weaponSwitchRoutine;
		}
		else
		{
			return null;
		}
	}

	private Coroutine _weaponSwitchRoutine;

	private void StopWeaponSwitchRoutine()
	{
		if (_weaponSwitchRoutine != null)
		{
			StopCoroutine(_weaponSwitchRoutine);
			_weaponSwitchRoutine = null;
			isSwitchingWeapons = false; // évite un flag bloqué si on stoppe au milieu d'un switch (étape 3)
		}
	}

	/// <summary>Switch d'arme + attend la fin (équivalent async de "SwitchWeapons(); do yield return null; while (IsSwitchingWeapons)") — étape 3.</summary>
	public async Task SwitchWeaponsAsync(bool weaponsReady)
	{
		SwitchWeapons(weaponsReady);
		await WaitSwitchDoneAsync();
	}

	public async Task SwitchWeaponAsync(Weapon newWeapon)
	{
		SwitchWeapon(newWeapon);
		await WaitSwitchDoneAsync();
	}

	/// <summary>Attend la fin du switch d'arme en cours.</summary>
	public async Task WaitSwitchDoneAsync()
	{
		while (isSwitchingWeapons)
			await Task.Yield();
	}

	/// <summary>Pont coroutine pour les états FSM (IEnumerator) : "do yield return null; while (IsSwitchingWeapons)".</summary>
	public Coroutine WaitSwitchDone() => StartCoroutine(DoWaitSwitchDone());

	private IEnumerator DoWaitSwitchDone()
	{
		do { yield return null; } while (isSwitchingWeapons);
	}

	/// <summary>Attend que le perso soit idle : plus de switch d'arme ni d'event d'anim en attente.</summary>
	public async Task WaitUntilIdleAsync()
	{
		while (!IsIdle)
			await Task.Yield();
	}

	public bool IsIdle => !isSwitchingWeapons && !IsWaitingEvents;

	public Weapon GetWeaponInHand() => weaponInHand;

	public bool WeaponsSwitched() => weaponInHand != Weapon.Relax;

	public void WeaponChanged()
	{
		if (!started) return;
		SwitchWeapons(true);
	}
	
	public WeaponRenderer[] GetWeaponRenderers() => weaponRenderers;
	
	#region PRIVATE
	private CharacterAnimationEvent _characterAnimationEvent;
	private CharacterEntity _selfCharacter;
	private readonly Dictionary<EventType, List<TaskCompletionSource<bool>>> _eventWaiters = new Dictionary<EventType, List<TaskCompletionSource<bool>>>();
	private Weapon weaponInHand = Weapon.Relax;
	private bool hasSwitchOnTrigger, hasSwitchOffTrigger, isSwitchingWeapons;
	private float weaponSwitchTimer;
	private float lastTimeUsedItem;
	private WeaponRenderer[] weaponRenderers;
	private float timeAiming;
	private bool started;
	
	private void Awake()
	{
		_selfCharacter = GetComponent<CharacterEntity>();
		if (!_selfCharacter)
		{
			Debug.LogWarning(this + " has no CharacterController");
			enabled = false;
			return;
		}
		
		if (!animator)
		{
			Debug.LogWarning(this + " disabled because no animator assigned");
			enabled = false;
			return;
		}
		
		_characterAnimationEvent = animator.GetComponent<CharacterAnimationEvent>();
		if(!_characterAnimationEvent) _characterAnimationEvent = animator.gameObject.AddComponent<CharacterAnimationEvent>();
		
		if(!rpgAnimationHandler) rpgAnimationHandler = GetComponent<RPGAnimationHandler>();
		if(!rpgAnimationHandler) rpgAnimationHandler = GetComponentInChildren<RPGAnimationHandler>();
		//if (rpgAnimationHandler) rpgAnimationHandler.name = rpgAnimationHandler.name + " (" + name + ")";

		weaponRenderers = GetComponentsInChildren<WeaponRenderer>();
		
		foreach(var wp in weaponRenderers)
			wp.gameObject.SetActive(false);
		
		ApplyProfile();
		if (!_profile) CacheParameterHashes();
		ResolveDriver(); // mode legacy : hashs depuis les champs sérialisés
	}
	
	#region ANIMATION PROFILE (étape 1 : source de vérité data-driven, comportement préservé)
	private AnimationProfile _profile;
	private IAnimationDriver _driver = NullAnimationDriver.Instance;
	private HashSet<int> _validParamHashes;
	private int _movingHash, _velocityXHash, _velocityZHash;
	private bool _hasMovingParam, _hasVelocityXParam, _hasVelocityZParam;
	
	/// <summary>Applique le AnimationProfile assigné sur les champs existants (valeurs identiques aux champs sérialisés après migration).</summary>
	private void ApplyProfile()
	{
		_profile = profile;
		if (!_profile)
		{
			return; // mode legacy : les champs sérialisés sont utilisés tels quels
		}
		
		if (_profile.animatorController && animator)
		{
			animator.runtimeAnimatorController = _profile.animatorController;
		}
		
		parameters.moving = _profile.movingBool;
		parameters.velocityX = _profile.velocityXFloat;
		parameters.velocityZ = _profile.velocityZFloat;
		parameters.runTrigger = _profile.runTrigger;
		parameters.attackTrigger = _profile.attackTrigger;
		parameters.getHitTrigger = _profile.getHitTrigger;
		parameters.deathTrigger = _profile.deathTrigger;
		parameters.reviveTrigger = _profile.reviveTrigger;
		parameters.detectEnemyTrigger = _profile.detectEnemyTrigger;
		parameters.switchOnTrigger = _profile.switchOnTrigger;
		parameters.switchOffTrigger = _profile.switchOffTrigger;
		parameters.instantSwitchTrigger = _profile.instantSwitchTrigger;
		
		velocityScale = _profile.velocityScale;
		switchWeaponExtraTime = _profile.switchWeaponExtraTime;
		waitToRelaxTime = _profile.waitToRelaxTime;
		itemUsedTime = _profile.itemUsedTime;
		reloadAnimDuration = _profile.reloadAnimDuration;
		shouldSwitchWeaponWhenDamaged = _profile.shouldSwitchWeaponWhenDamaged;
		
		eventTypes = new List<EventType>(_profile.eventTypes);
		
		if (!_profile.useRpgPackDriver)
		{
			rpgAnimationHandler = null;
		}
		
		CacheParameterHashes();
		ValidateProfileParameters();
	}
	
	private void ResolveDriver()
	{
		_driver = rpgAnimationHandler ? (IAnimationDriver)new RpgPackAnimationDriver(rpgAnimationHandler) : NullAnimationDriver.Instance;
	}

	private void CacheParameterHashes()
	{
		_validParamHashes = new HashSet<int>();
		if (animator && animator.runtimeAnimatorController)
		{
			foreach (var p in animator.parameters)
			{
				_validParamHashes.Add(p.nameHash);
			}
		}
		
		_hasMovingParam = TryCacheHash(parameters.moving, out _movingHash);
		_hasVelocityXParam = TryCacheHash(parameters.velocityX, out _velocityXHash);
		_hasVelocityZParam = TryCacheHash(parameters.velocityZ, out _velocityZHash);
	}
	
	private static bool TryCacheHash(string param, out int hash)
	{
		hash = 0;
		if (string.IsNullOrWhiteSpace(param)) return false;
		hash = Animator.StringToHash(param);
		return true;
	}
	
	/// <summary>Warn une fois si le profil référence un paramètre absent du contrôleur (faute de frappe).</summary>
	private void ValidateProfileParameters()
	{
		if (!_profile || _validParamHashes == null || _validParamHashes.Count == 0) return;
		CheckParam(parameters.moving);
		CheckParam(parameters.velocityX);
		CheckParam(parameters.velocityZ);
		CheckParam(parameters.runTrigger);
		CheckParam(parameters.attackTrigger);
		CheckParam(parameters.getHitTrigger);
		CheckParam(parameters.deathTrigger);
		CheckParam(parameters.reviveTrigger);
		CheckParam(parameters.detectEnemyTrigger);
		CheckParam(parameters.switchOnTrigger);
		CheckParam(parameters.switchOffTrigger);
		CheckParam(parameters.instantSwitchTrigger);
		foreach (var a in _profile.actions)
		{
			CheckParam(a.trigger);
		}
	}
	
	private void CheckParam(string param)
	{
		if (string.IsNullOrWhiteSpace(param)) return;
		if (!_validParamHashes.Contains(Animator.StringToHash(param)))
		{
			Debug.LogWarning(this + " AnimationProfile '" + _profile.name + "' : paramètre d'animator inconnu '" + param + "' (contrôleur : " + (animator && animator.runtimeAnimatorController ? animator.runtimeAnimatorController.name : "null") + ")");
		}
	}
	#endregion

	private void OnEnable()
	{
		activeInstances.Add(this);
		
		_characterAnimationEvent.onCharacterAnimationEvent += OnCharacterAnimationEvent;
		RoomTrigger.onChanged += OnRoomsChanged;

		GameTurnManager.Instance.onSceneLoaded += OnSceneLoaded;

		_selfCharacter.onMoved += OnCharacterMoved;
		_selfCharacter.onHealed += OnHealed;
		_selfCharacter.onDamaged += OnDamaged;
		_selfCharacter.onDead += OnDead;
		_selfCharacter.onRevive += OnRevive;
		_selfCharacter.onUseAction += OnUseAction;
		_selfCharacter.turnStarted += OnTurnStarted;
		_selfCharacter.turnEnded += OnTurnEnded;
		_selfCharacter.onDamagedBy += OnDamagedBy;
		_selfCharacter.onAiming += OnAiming;

		if (_selfCharacter.TryGetComponent(out CharacterDetection detection))
		{
			detection.onCharacterDetected += OnCharacterDetected;
		}
	}

	private void OnDisable()
	{
		activeInstances.Remove(this);
		
		RoomTrigger.onChanged -= OnRoomsChanged;
		_characterAnimationEvent.onCharacterAnimationEvent -= OnCharacterAnimationEvent;

		GameTurnManager.Instance.onSceneLoaded -= OnSceneLoaded;
		
		_selfCharacter.onMoved -= OnCharacterMoved;
		_selfCharacter.onHealed -= OnHealed;
		_selfCharacter.onDamaged -= OnDamaged;
		_selfCharacter.onDead -= OnDead;
		_selfCharacter.onRevive -= OnRevive;
		_selfCharacter.onUseAction -= OnUseAction;
		_selfCharacter.turnStarted -= OnTurnStarted;
		_selfCharacter.turnEnded -= OnTurnEnded;
		_selfCharacter.onDamagedBy -= OnDamagedBy;
		_selfCharacter.onAiming -= OnAiming;
		
		StopAllCoroutines();
		CompleteAllWaiters(false);

		if (_selfCharacter.TryGetComponent(out CharacterDetection detection))
		{
			detection.onCharacterDetected -= OnCharacterDetected; // fix étape 2 : c'était += (fuite / double abonnement)
		}
	}

	private bool hasDetectedEnemy;
	private void OnCharacterDetected(CharacterEntity other)
	{
		if (_selfCharacter.IsEnemyTo(other) && !_selfCharacter.IsDead() && _selfCharacter.IsCharacterRevealed())
		{
			if (!hasDetectedEnemy)
			{
				hasDetectedEnemy = true;
				TrySetTrigger(parameters.detectEnemyTrigger);
			}
		}
	}

	private void OnSceneLoaded()
	{
		hasSwitchOnTrigger = !string.IsNullOrWhiteSpace(parameters.switchOnTrigger);
		hasSwitchOffTrigger = !string.IsNullOrWhiteSpace(parameters.switchOffTrigger);

		hasDetectedEnemy = false;
		weaponInHand = Weapon.Relax;
		
		if (!_selfCharacter.IsDead())
		{
			TrySetFloat(parameters.velocityX, 0.0f);      
			TrySetFloat(parameters.velocityZ, 0.0f);        
			TrySetBool(parameters.moving, false);
		}
		
		StartCoroutine("WeaponSwitchCoroutine");
	}

	private void OnCharacterAnimationEvent(EventType eventType)
	{
		RegisterAnimationEvent(eventType);
	}
	
	private void OnTurnStarted()
	{
	}

	private void OnTurnEnded()
	{
	}

	private void OnRoomsChanged()
	{
	}

	//public UnityEvent onHealed;
	private void OnHealed(float amount)
	{
		_selfCharacter.FloatingText(LanguageSettings.Main.Heal);
		//onHealed?.Invoke();
	}

	//public UnityEvent onDamaged;
	private void OnDamaged(float amount)
	{
		_selfCharacter.FloatingText(Mathf.CeilToInt(amount).ToString());
		TrySetTrigger(parameters.getHitTrigger);
		//onDamaged?.Invoke();
		_driver.GetHit();
	}

	//public UnityEvent onDead;
	private void OnDead()
	{
		hasDetectedEnemy = false;
		isSwitchingWeapons = false;
		
		TrySetTrigger(parameters.deathTrigger);
		
		_driver.Death();
		
		UpdateWeaponRenderers();
		CompleteAllWaiters(false); // débloque les WaitEventAsync en cours (l'ancien code faisait yield break sur IsDead)
		StopAllCoroutines();
	}

	private void OnRevive()
	{
		isSwitchingWeapons = false;
		
		TrySetTrigger(parameters.reviveTrigger);
		
		_driver.Revive();
		
		UpdateWeaponRenderers();
		StartCoroutine("WeaponSwitchCoroutine");
	}

	private void OnUseAction(CharacterAction actionType, object args = null) => PlayAction(actionType, args);

	/// <summary>Joue l'animation associée à une action (étape 4) : trigger de la table "actions" du profil
	/// (fallback: champs legacy run/attack) + driver (emotes pack: Interact->Activate, PickupItem->Pickup, DrinkItem->Drink, Reload->Reload).</summary>
	public void PlayAction(CharacterAction action, object args = null)
	{
		if(debugMode > 0) Debug.Log(this + " PlayAction " + action + " " + args);

		if (action == CharacterAction.Attack)
		{
			if (_driver.IsPackDriver)
			{
				InstantSwitchWeapons(true);
				_driver.Attack(weaponInHand);
			}

			if (args is CharacterEntity)
			{
				_selfCharacter.FloatingText(LanguageSettings.Main.TakeThis);
			}
		}

		if (IsItemAction(action))
		{
			lastTimeUsedItem = Time.time;
		}

		_driver.PlayAction(action); // emotes pack

		var trigger = ResolveActionTrigger(action);
		if (!string.IsNullOrWhiteSpace(trigger))
		{
			TrySetTrigger(trigger);
		}
	}

	private string ResolveActionTrigger(CharacterAction action)
	{
		if (_profile && _profile.TryGetAction(action, out var actionAnim) && !string.IsNullOrWhiteSpace(actionAnim.trigger))
			return actionAnim.trigger;
		if (action == CharacterAction.Run) return parameters.runTrigger;      // fallback legacy
		if (action == CharacterAction.Attack) return parameters.attackTrigger; // fallback legacy
		return null;
	}

	private static bool IsItemAction(CharacterAction action) => action switch
	{
		CharacterAction.UseItem or CharacterAction.GiveItem or CharacterAction.DropItem
			or CharacterAction.PickupItem or CharacterAction.LaunchItem or CharacterAction.DrinkItem => true,
		_ => false,
	};

	/// <summary>Joue l'action puis attend son event d'anim (table du profil) ; si aucun event déclaré, attend fallbackDuration.
	/// true = event reçu, false = fallback/timeout/mort.</summary>
	public async Task<bool> PlayActionAsync(CharacterAction action, object args = null, float timeout = 6.0f)
	{
		PlayAction(action, args);

		var waitEvent = EventType.Undefined;
		var fallback = 0f;
		if (_profile && _profile.TryGetAction(action, out var actionAnim))
		{
			waitEvent = actionAnim.waitEvent;
			fallback = actionAnim.fallbackDuration;
		}

		if (waitEvent != EventType.Undefined && HasAnimationEvent(waitEvent))
			return await WaitEventAsync(waitEvent, timeout);

		if (fallback > 0f)
			await AsyncWait.Seconds(fallback);

		return false;
	}

	private void OnDamagedBy(CharacterEntity other, float amount)
	{
		if(shouldSwitchWeaponWhenDamaged && !_selfCharacter.IsDead())
			InstantSwitchWeapons(true);
	}

	private void OnAiming(bool value, Vector3 position)
	{
		if (!value) 
			timeAiming = 0f;
		
		if(CharacterEntity.debugAim > 2) Debug.Log(this + " OnAiming " + value + " " + position + " " + timeAiming.ToString("N2"));
		
		if (_driver.IsPackDriver && !_selfCharacter.GetCurrentWeapon().noAim)
		{
			_driver.Aim(value, position, _driver.GetRightWeapon() == Weapon.TwoHandBow ? Mathf.Clamp01(timeAiming) : 0f);
		}
		
		if (value) 
			timeAiming += Time.deltaTime;
	}

	private void OnCharacterMoved()
	{
	}

	private void UpdateWeaponRenderers()
	{
		_selfCharacter.HasItemToUse(out var itemToUse);
		
		if(debugMode > 0) Debug.Log(this + " UpdateWeaponRenderers weaponInHand=" + weaponInHand + " itemToUse=" + itemToUse);
		
		foreach (var wpr in weaponRenderers)
		{
			if (itemToUse)
			{
				wpr.gameObject.SetActive(wpr.inHand && wpr.rpgWeapon == itemToUse.GetWeaponInHand() && itemToUse.CompareTags(wpr.itemTags));
			}
			else if (!wpr.isLeft)
			{
				wpr.gameObject.SetActive( (wpr.inHand && wpr.rpgWeapon == weaponInHand) 
					|| (wpr.offHand && wpr.rpgWeapon != weaponInHand && wpr.rpgWeapon == _selfCharacter.GetCurrentWeapon().rpgWeaponR));
			}
			else
			{
				wpr.gameObject.SetActive(false);
			}
		}
	}

	private IEnumerator DoWeaponSwitch()
	{
		isSwitchingWeapons = true;
		if (debugMode > 0) Debug.Log(this + " DoWaitSwitchWeapons > " + weaponInHand);
		
		if (weaponInHand == Weapon.Relax && hasSwitchOffTrigger)
		{
			if (debugMode > 0) Debug.Log(this + " DoWaitSwitchWeapons hasSwitchOffTrigger " + parameters.switchOffTrigger);
			animator.SetTrigger(parameters.switchOffTrigger);
			if(HasAnimationEvent(EventType.WeaponSwitch)) yield return WaitEvent(EventType.WeaponSwitch);
		}

		else if (weaponInHand != Weapon.Relax && hasSwitchOnTrigger)
		{
			if (debugMode > 0) Debug.Log(this + " DoWaitSwitchWeapons hasSwitchOnTrigger " + parameters.switchOnTrigger);
			animator.SetTrigger(parameters.switchOnTrigger);
			if(HasAnimationEvent(EventType.WeaponSwitch)) yield return WaitEvent(EventType.WeaponSwitch);
		}

		if (_driver.IsPackDriver)
		{
			var switchRoutine = _driver.StartWeaponSwitch(weaponInHand);
			if (switchRoutine != null) yield return switchRoutine;
			
			var startedTime = Time.time;
			do
			{
				yield return null;
				if (Time.time - startedTime > Consts.CharacterAnimTimeout)
				{
					Debug.LogWarning(this + " DoWaitSwitchWeapons timedout!");
					break;
				}
			} while (_driver.IsSwitchingWeapons());
		}

		UpdateWeaponRenderers();

		yield return new WaitForSeconds(switchWeaponExtraTime);
		yield return null;
		
		if (debugMode > 0) Debug.Log(this + " weapon switched" );
		isSwitchingWeapons = false;
		_weaponSwitchRoutine = null;
	}

	private IEnumerator WeaponSwitchCoroutine()
	{
		if(!_selfCharacter.IsDead())
			InstantSwitchWeapons(false, true);
		
		yield return new WaitForSeconds(switchWeaponExtraTime);

		started = true;
		
		while (true)
		{
			yield return null;

			if (_selfCharacter.IsDead() || !_selfCharacter.IsCharacterRevealed())
			{
				continue;
			}
			
//			if(debugMode > 1) Debug.Log(this + " isSwitchingWeapons=" + isSwitchingWeapons + " lastTimeWeaponSwitched=" + lastTimeWeaponSwitched);
			
			if (isSwitchingWeapons)
			{
				weaponSwitchTimer = waitToRelaxTime;
			}

			if (!isSwitchingWeapons && !_selfCharacter.HasItemToUse(out var itemToUse))
			{
				if (_selfCharacter.IsAiming() || _selfCharacter.InBattle())
				{
					if (Time.time - lastTimeUsedItem >= itemUsedTime)
						SwitchWeapons(true);
				}
				else if (!isSwitchingWeapons && !_selfCharacter.IsActing())
				{
					if(weaponSwitchTimer <= 0)
						SwitchWeapons(false);
				}
			}
			
			if(weaponSwitchTimer > 0)
			{
				weaponSwitchTimer -= Time.deltaTime;
			}
		}
	}
	
	#region EVENT WAITERS (TCS par type d'event — étape 2 : plus de liste partagée qui s'écrasait)
	/// <summary>Attend qu'un event d'animation (émis par un clip) soit reçu. true = reçu, false = timeout/mort.</summary>
	public async Task<bool> WaitEventAsync(EventType eventType, float timeout = 6.0f)
	{
		return await WaitAnyAsync(timeout, eventType);
	}

	/// <summary>Attend le PREMIER event parmi eventTypes (ex: Hit ou Shoot). true = reçu, false = timeout/mort.</summary>
	public Task<bool> WaitEventsAsync(params EventType[] eventTypes) => WaitEventsAsync(6.0f, eventTypes);

	public async Task<bool> WaitEventsAsync(float timeout, params EventType[] eventTypes)
	{
		if (eventTypes == null || eventTypes.Length == 0) return true;
		return await WaitAnyAsync(timeout, eventTypes);
	}

	private async Task<bool> WaitAnyAsync(float timeout, params EventType[] eventTypes)
	{
		var tcs = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
		foreach (var e in eventTypes) AddWaiter(e, tcs);
		if (debugMode > 0) Debug.Log(this + " WaitEventAsync " + Utils.ArrayStr(eventTypes));
		try
		{
			if (timeout > 0f)
			{
				var end = Time.time + timeout;
				while (!tcs.Task.IsCompleted && Time.time < end)
					await Task.Yield();
				if (!tcs.Task.IsCompleted)
				{
					Debug.LogWarning(this + " WaitEventAsync timeout! " + Utils.ArrayStr(eventTypes));
					return false;
				}
			}
			else
			{
				await tcs.Task;
			}
			return tcs.Task.Result;
		}
		finally
		{
			foreach (var e in eventTypes) RemoveWaiter(e, tcs);
		}
	}

	private static IEnumerator WaitBridge(Task<bool> task)
	{
		while (!task.IsCompleted) yield return null;
	}

	private void AddWaiter(EventType eventType, TaskCompletionSource<bool> tcs)
	{
		if (!_eventWaiters.TryGetValue(eventType, out var list))
		{
			list = new List<TaskCompletionSource<bool>>();
			_eventWaiters[eventType] = list;
		}
		list.Add(tcs);
	}

	private void RemoveWaiter(EventType eventType, TaskCompletionSource<bool> tcs)
	{
		if (_eventWaiters.TryGetValue(eventType, out var list))
			list.Remove(tcs);
	}

	/// <summary>Appelé quand un clip émet un event : ne débloque QUE les waiters de ce type.</summary>
	private void RegisterAnimationEvent(EventType eventType)
	{
		if (!_eventWaiters.TryGetValue(eventType, out var list) || list.Count == 0) return;
		if (debugMode > 0) Debug.Log(this + " OnCharacterAnimationEvent " + eventType);
		foreach (var tcs in list) tcs.TrySetResult(true);
		list.Clear();
	}

	private void CompleteAllWaiters(bool result)
	{
		foreach (var kv in _eventWaiters)
		{
			foreach (var tcs in kv.Value) tcs.TrySetResult(result);
			kv.Value.Clear();
		}
	}
	#endregion

	/// <summary>Déclenche OnHit() sur le(s) WeaponRenderer de l'arme en main (fallback : tous) — étape 2.</summary>
	public void NotifyHit()
	{
		if (weaponRenderers == null || weaponRenderers.Length == 0) return;
		var inHand = weaponRenderers.Where(w => w.rpgWeapon == weaponInHand).ToArray();
		foreach (var wp in (inHand.Length > 0 ? inHand : weaponRenderers))
			wp.OnHit();
	}

	// TODO keep for later?
	private bool TrySetFloat(string param, float value)
	{
		if (string.IsNullOrWhiteSpace(param)) return false;
		animator.enabled = true;
		animator.SetFloat(param, value);
		return true;
	}

	private bool TrySetBool(string param, bool value)
	{
		if (string.IsNullOrWhiteSpace(param)) return false;
		animator.enabled = true;
		animator.SetBool(param, value);
		return true;
	}

	private bool TrySetInteger(string param, int value)
	{
		if (string.IsNullOrWhiteSpace(param)) return false;
		animator.enabled = true;
		animator.SetInteger(param, value);
		return true;
	}

	private bool TrySetTrigger(string param)
	{
		if (string.IsNullOrWhiteSpace(param)) return false;
		animator.enabled = true;
		animator.SetTrigger(param);
		return true;
	}

	private bool TryResetTrigger(string param)
	{
		if (string.IsNullOrWhiteSpace(param)) return false;
		animator.ResetTrigger(param);
		return true;
	}

	private bool TrySetFloat(int hash, bool hasParam, float value)
	{
		if (!hasParam) return false;
		animator.enabled = true;
		animator.SetFloat(hash, value);
		return true;
	}

	private bool TrySetBool(int hash, bool hasParam, bool value)
	{
		if (!hasParam) return false;
		animator.enabled = true;
		animator.SetBool(hash, value);
		return true;
	}

	private void LateUpdate()
	{
		var localVelocity = _selfCharacter.GetVelocity();
		var isMoving = _selfCharacter.IsMoving();
		/*if (minMovePointsToRun >= 0f && _selfCharacter.HasUsedAction(CharacterAction.Run) && _selfCharacter.HasMovePoints(minMovePointsToRun) && _selfCharacter.IsCurrentTurn())
		{
			isMoving = isMoving || forceRunning; // force running
			localVelocity = Vector3.forward * _selfCharacter.GetAgent().GetMaxSpeed();
		}*/
		TrySetFloat(_velocityXHash, _hasVelocityXParam, 0);      
		TrySetFloat(_velocityZHash, _hasVelocityZParam, localVelocity.magnitude * velocityScale);  
		TrySetBool(_movingHash, _hasMovingParam, isMoving);
	}

	private void OnGUI()
	{
		if (debugMode > 0)
		{
			var debugString = weaponInHand.ToString();
			if (weaponSwitchTimer > 0) debugString += "\n" + weaponSwitchTimer.ToString("N2");
			Utils.DrawWorldGUI(transform.position, debugString);
		}
	}

	#endregion
}

