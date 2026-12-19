using System.Collections.Generic;
using UnityEngine;

/// <summary>État lu par les règles de curseur à chaque frame (étape 2 du refactor GameInput).</summary>
public struct CursorContext
{
	public int mouseOverPortrait;
	public ItemData itemToUse;
	public ItemData draggedItem;
	public ItemData mouseOverItem;
	public bool isWaiting;
	public bool isLoading;
	public System.Action clearTransientItemState; // effet de bord (ex. Waiting : clear itemToUse/draggedItem/mouseOverItem)
}

/// <summary>Une règle de curseur : retourne un CursorType si elle s'applique, sinon null. Évaluée par priorité (ordre d'ajout).</summary>
public interface ICursorRule
{
	CursorType? Evaluate(in MousePick pick, in CursorContext ctx);
}

/// <summary>
/// Contrôleur de curseur : liste ordonnée de règles (index 0 = plus haute priorité) ;
/// la première règle qui retourne un CursorType gagne, sinon on garde le curseur courant (fallback).
/// Remplace la cascade de "if" en fin de GameInput.Update.
/// </summary>
public class CursorController
{
	private readonly List<ICursorRule> _rules = new List<ICursorRule>();

	public void AddRule(ICursorRule rule) => _rules.Add(rule);
	public void ClearRules() => _rules.Clear();

	public CursorType Resolve(in MousePick pick, in CursorContext ctx, CursorType fallback)
	{
		foreach (var rule in _rules)
		{
			var result = rule.Evaluate(pick, ctx);
			if (result.HasValue)
				return result.Value;
		}
		return fallback;
	}
}

// --- règles (ajoutées dans GameInput.Awake par ordre de priorité décroissante) ---

public class LoadingCursorRule : ICursorRule
{
	public CursorType? Evaluate(in MousePick pick, in CursorContext ctx) => ctx.isLoading ? CursorType.Loading : (CursorType?)null;
}

public class WaitingCursorRule : ICursorRule
{
	public CursorType? Evaluate(in MousePick pick, in CursorContext ctx)
	{
		if (!ctx.isWaiting) return null;
		ctx.clearTransientItemState?.Invoke(); // même effet de bord que l'ancien "if (IsWaiting)"
		return CursorType.Waiting;
	}
}

public class DragItemCursorRule : ICursorRule
{
	public CursorType? Evaluate(in MousePick pick, in CursorContext ctx) => ctx.draggedItem ? CursorType.Drag : (CursorType?)null;
}

public class UseItemCursorRule : ICursorRule
{
	public CursorType? Evaluate(in MousePick pick, in CursorContext ctx) => ctx.itemToUse ? CursorType.UseItem : (CursorType?)null;
}

public class MouseOverItemCursorRule : ICursorRule
{
	public CursorType? Evaluate(in MousePick pick, in CursorContext ctx) => ctx.mouseOverItem ? CursorType.Select : (CursorType?)null;
}

public class PortraitCursorRule : ICursorRule
{
	public CursorType? Evaluate(in MousePick pick, in CursorContext ctx)
	{
		if (!CharacterEntity.TryGetPartyCharacter(ctx.mouseOverPortrait, out var portraitChar)) return null;
		return ctx.itemToUse && ctx.itemToUse.CanBeUsedOn(portraitChar) ? CursorType.UseItem : CursorType.Select;
	}
}
