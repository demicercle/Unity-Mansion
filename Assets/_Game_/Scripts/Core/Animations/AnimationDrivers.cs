using UnityEngine;
using RPGCharacterAnims.Lookups;

/// <summary>
/// Driver d'animation (étape 3) : encapsule le pack ExplosiveLLC (RPGAnimationHandler) pour que
/// CharacterAnimation n'ait plus de branches "if (rpgAnimationHandler)".
/// Une créature sans pack utilise <see cref="NullAnimationDriver"/> (les triggers du AnimationProfile suffisent).
/// </summary>
public interface IAnimationDriver
{
	bool IsPackDriver { get; }
	void Attack(Weapon weaponInHand);
	void GetHit();
	void Death();
	void Revive();
	void Aim(bool aiming, Vector3 target, float bowPull);
	void InstantWeaponSwitch(Weapon weapon);
	Coroutine StartWeaponSwitch(Weapon weapon);
	bool IsSwitchingWeapons();
	Weapon GetRightWeapon();
	void PlayAction(CharacterAction action);
}

/// <summary>Driver "rien" pour les créatures sans pack RPG.</summary>
public class NullAnimationDriver : IAnimationDriver
{
	public static readonly NullAnimationDriver Instance = new NullAnimationDriver();
	public bool IsPackDriver => false;
	public void Attack(Weapon weaponInHand) { }
	public void GetHit() { }
	public void Death() { }
	public void Revive() { }
	public void Aim(bool aiming, Vector3 target, float bowPull) { }
	public void InstantWeaponSwitch(Weapon weapon) { }
	public Coroutine StartWeaponSwitch(Weapon weapon) => null;
	public bool IsSwitchingWeapons() => false;
	public Weapon GetRightWeapon() => Weapon.Relax;
	public void PlayAction(CharacterAction action) { }
}

/// <summary>Driver qui délègue au RPGAnimationHandler (pack ExplosiveLLC).</summary>
public class RpgPackAnimationDriver : IAnimationDriver
{
	private readonly RPGAnimationHandler handler;
	public RpgPackAnimationDriver(RPGAnimationHandler handler) { this.handler = handler; }
	public bool IsPackDriver => true;
	public void Attack(Weapon weaponInHand) => handler.Attack(weaponInHand);
	public void GetHit() => handler.GetHit();
	public void Death() => handler.Death();
	public void Revive() => handler.Revive();
	public void Aim(bool aiming, Vector3 target, float bowPull) => handler.Aim(aiming, target, bowPull);
	public void InstantWeaponSwitch(Weapon weapon) => handler.InstantWeaponSwitch(weapon);
	public Coroutine StartWeaponSwitch(Weapon weapon) => handler.StartWeaponSwitch(weapon);
	public bool IsSwitchingWeapons() => handler.IsSwitchingWeapons();
	public Weapon GetRightWeapon() => handler.GetRightWeapon();
	/// <summary>Emotes du pack mappées sur les actions (étape 4) ; le reste passe par les triggers du profil.</summary>
	public void PlayAction(CharacterAction action)
	{
		switch (action)
		{
			case CharacterAction.Interact: handler.Activate(); break;   // ouvrir une porte / activer un levier
			case CharacterAction.PickupItem: handler.Pickup(); break;     // ramasser un objet
			case CharacterAction.DrinkItem: handler.Drink(); break;       // boire (soda)
			case CharacterAction.Reload: handler.Reload(); break;         // recharger
		}
	}
}
