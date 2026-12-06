using System.Collections.Generic;
using UnityEngine;

/// <summary>Actions de clic fournies par GameInput (étape 3 : les corps Click* restent dans GameInput pour l'instant).</summary>
public struct ClickActions
{
	public CharacterEntity selectedCharacter;
	public ItemData itemToUse;
	public System.Func<CharacterEntity, bool> canAssignOnClick;
	public System.Action<RaycastHit> clickAiming;
	public System.Action<CharacterEntity> clickCharacter;
	public System.Action<PropComponent> clickProp;
	public System.Action<IAttackable> clickAttackable;
	public System.Action<Vector3> clickNavigation;
	public System.Action clearItemToUse;
}

/// <summary>Un handler de clic : peut-il prendre ce pick, et quoi faire.</summary>
public interface IClickHandler
{
	bool CanHandle(in MousePick pick, in ClickActions actions);
	void Handle(in MousePick pick, in ClickActions actions);
}

/// <summary>
/// Dispatcher de clic gauche : chaîne ordonnée de IClickHandler évaluée sur le MousePick partagé
/// (étape 3 du refactor GameInput). Remplace le dispatch if/else de OnInputLeftClick.
/// </summary>
public class ClickDispatcher
{
	private readonly List<IClickHandler> _handlers = new List<IClickHandler>();

	public void AddHandler(IClickHandler handler) => _handlers.Add(handler);
	public void ClearHandlers() => _handlers.Clear();

	/// <summary>Exécute le premier handler qui accepte le pick. Retourne true si le clic a été pris en charge.</summary>
	public bool Dispatch(in MousePick pick, in ClickActions actions)
	{
		foreach (var handler in _handlers)
		{
			if (handler.CanHandle(pick, actions))
			{
				handler.Handle(pick, actions);
				return true;
			}
		}
		return false;
	}

	/// <summary>Navigation ou interaction sans cible (fallback navigation de l'ancien code).</summary>
	public static bool IsNavigationLike(in MousePick pick) =>
		pick.kind == MousePick.Navigation ||
		(pick.kind == MousePick.Interaction && !pick.character && !pick.prop && pick.attackable == null); // IAttackable = interface, pas d'opérateur bool implicite Unity
}

// --- handlers (ajoutés dans GameInput.Awake dans cet ordre = priorité) ---

public class AimClickHandler : IClickHandler
{
	public bool CanHandle(in MousePick pick, in ClickActions a) =>
		pick.kind == MousePick.Aim && a.selectedCharacter && a.canAssignOnClick(a.selectedCharacter);
	public void Handle(in MousePick pick, in ClickActions a) => a.clickAiming(pick.aimHit);
}

public class CharacterClickHandler : IClickHandler
{
	public bool CanHandle(in MousePick pick, in ClickActions a) => pick.kind == MousePick.Interaction && pick.character;
	public void Handle(in MousePick pick, in ClickActions a) => a.clickCharacter(pick.character);
}

public class PropClickHandler : IClickHandler
{
	public bool CanHandle(in MousePick pick, in ClickActions a) => pick.kind == MousePick.Interaction && !pick.character && pick.prop;
	public void Handle(in MousePick pick, in ClickActions a) => a.clickProp(pick.prop);
}

public class AttackableClickHandler : IClickHandler
{
	public bool CanHandle(in MousePick pick, in ClickActions a) => pick.kind == MousePick.Interaction && !pick.character && !pick.prop && pick.attackable != null;
	public void Handle(in MousePick pick, in ClickActions a) => a.clickAttackable(pick.attackable);
}

public class UseItemAtHandler : IClickHandler
{
	public bool CanHandle(in MousePick pick, in ClickActions a) =>
		ClickDispatcher.IsNavigationLike(pick) && a.selectedCharacter && a.itemToUse
		&& a.itemToUse.CanBeUsedAt(pick.hit.point) && a.selectedCharacter.CanUseItem(a.itemToUse);
	public void Handle(in MousePick pick, in ClickActions a)
	{
		a.selectedCharacter.Routines.AssignUseItemAt(a.itemToUse, pick.hit.point);
		a.clearItemToUse();
	}
}

public class NavigationClickHandler : IClickHandler
{
	// navigation seulement si aucun item armé (sinon l'ancien code ne faisait rien si la position était invalide pour l'item)
	public bool CanHandle(in MousePick pick, in ClickActions a) =>
		ClickDispatcher.IsNavigationLike(pick) && !(a.selectedCharacter && a.itemToUse);
	public void Handle(in MousePick pick, in ClickActions a) => a.clickNavigation(pick.hit.point);
}
