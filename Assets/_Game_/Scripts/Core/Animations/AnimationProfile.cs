using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Profil d'animation d'une créature (asset data-driven).
/// Remplace progressivement le struct "Parameters" + les timings sérialisés sur CharacterAnimation :
/// ajouter une créature animée = 1 prefab + 1 asset Profile, sans toucher au code.
/// Les noms de paramètres sont validés contre le contrôleur à l'Awake (warning si inconnu),
/// et l'inspector AnimationProfileEditor propose des dropdowns peuplées depuis le contrôleur.
/// </summary>
[CreateAssetMenu(fileName = "Profile_", menuName = "Game/Animation Profile")]
public class AnimationProfile : ScriptableObject
{
	[Serializable]
	public struct ActionAnim
	{
		public CharacterAction action;
		[Tooltip("Trigger posé sur l'Animator (vide = pas d'anim spécifique pour cette action)")]
		public string trigger;
		[Tooltip("Event d'animation (émis par le clip) attendu en fin d'action")]
		public CharacterAnimation.EventType waitEvent;
		[Min(0f)] [Tooltip("Durée de fallback si l'event n'est jamais émis (timeout)")]
		public float fallbackDuration;
	}

	[Header("Driver")]
	[Tooltip("true = passe par RPGAnimationHandler (pack ExplosiveLLC) ; false = simples triggers du profil")]
	public bool useRpgPackDriver = true;
	[Tooltip("Contrôleur assigné à l'Animator si renseigné (sinon celui du prefab est conservé). Sert aussi à valider les noms de paramètres.")]
	public RuntimeAnimatorController animatorController;

	[Header("Mouvement (écrits chaque frame)")]
	public string movingBool = "Moving";
	public string velocityXFloat = "Velocity X";
	public string velocityZFloat = "Velocity Z";
	[Min(0f)] public float velocityScale = 1f;

	[Header("Actions (triggers)")]
	public string runTrigger = "";
	public string attackTrigger = "";

	[Header("Réactions")]
	public string getHitTrigger = "GetHit";
	public string deathTrigger = "Death";
	public string reviveTrigger = "Revive";
	public string detectEnemyTrigger = "Scream";

	[Header("Armes")]
	public string switchOnTrigger = "";
	public string switchOffTrigger = "";
	public string instantSwitchTrigger = "";
	[Min(0f)] public float switchWeaponExtraTime = 0.5f;
	[Min(0f)] public float waitToRelaxTime = 3f;
	[Min(0f)] public float itemUsedTime = 1.2f;
	[Min(0f)] public float reloadAnimDuration = 2f;
	public bool shouldSwitchWeaponWhenDamaged = true;

	[Header("Action -> animation")]
	public List<ActionAnim> actions = new List<ActionAnim>();

	[Header("Events émis par les clips (animation events)")]
	public List<CharacterAnimation.EventType> eventTypes = new List<CharacterAnimation.EventType>();

	public bool TryGetAction(CharacterAction action, out ActionAnim actionAnim)
	{
		foreach (var a in actions)
		{
			if (a.action == action)
			{
				actionAnim = a;
				return true;
			}
		}
		actionAnim = default;
		return false;
	}
}
