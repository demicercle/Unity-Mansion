using System;
using System.Threading.Tasks;
using UnityEngine;

/// <summary>
/// Petites aides async (étape 3c) pour remplacer les "yield return" des boucles de
/// pilotage du GameTurnManager :
///  - <see cref="Seconds"/>  : timer en temps de jeu scalé (équivalent de WaitForSeconds) ;
///  - <see cref="While"/>    : attend frame par frame tant que la condition est vraie ;
///  - <see cref="DoWhile"/>  : idem mais attend toujours au moins une frame
///    (équivalent de "do { yield return null; } while (cond)").
/// À utiliser dans des méthodes "async Task" ; les continuations reviennent sur le
/// thread principal (SynchronizationContext Unity) à chaque "await Task.Yield()".
/// </summary>
public static class AsyncWait
{
	/// <summary>Attend N secondes en temps scalé (comme "yield return new WaitForSeconds(n)").</summary>
	public static async Task Seconds(float seconds)
	{
		if (seconds <= 0f) // WaitForSeconds(0) attend une frame
		{
			await Task.Yield();
			return;
		}

		var end = Time.time + seconds;
		while (Time.time < end)
			await Task.Yield();
	}

	/// <summary>Attend frame par frame tant que la condition est vraie.</summary>
	public static async Task While(Func<bool> condition)
	{
		while (condition != null && condition())
			await Task.Yield();
	}

	/// <summary>Attend frame par frame jusqu'à ce que la condition soit vraie (ou nulle).</summary>
	public static async Task Until(Func<bool> condition)
	{
		while (condition == null || !condition())
			await Task.Yield();
	}

	/// <summary>Attend au moins une frame, puis frame par frame tant que la condition est vraie ("do {} while").</summary>
	public static async Task DoWhile(Func<bool> condition)
	{
		do
		{
			await Task.Yield();
		} while (condition != null && condition());
	}
}
