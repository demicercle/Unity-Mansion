using System;
using System.Collections.Generic;
using System.Linq;
using IngameDebugConsole;
using UnityEngine;
using UnityEngine.SceneManagement;

public class ConsoleCommands : MonoBehaviour
{
	[ConsoleMethod("add_xp", "")]
	public static void AddXP(int amount)
	{
		if (CharacterSelection.TryGetSelectedCharacter(out CharacterEntity character))
			character.AddXP(amount, false, false);
	}
	
	[ConsoleMethod("add_xp_all", "")]
	public static void AddXPAll(int amount)
	{
		foreach (var partyChar in CharacterEntity.GetPartyCharacters())
		{
			partyChar.AddXP(amount, false, false);
		}
	}

	[ConsoleMethod("apply_dmg", "")]
	public static void ApplyDamage(int amount)
	{
		if(CharacterSelection.TryGetSelectedCharacter(out CharacterEntity character))
			character.TakeDamage(new DamageInfo()
			{
				amount = amount,
				isRanged = false
			}, null);
	}
	
	[ConsoleMethod("apply_dmg_any", "")]
	public static void ApplyDamageAny(string objectName, int amount)
	{
		foreach (var character in CharacterEntity.AllCharacters)
		{
			if (character.name.StartsWith(objectName))
			{
				character.TakeDamage(new DamageInfo()
				{
					amount = amount,
					isRanged = false
				}, null);
			}
		}
	}

	[ConsoleMethod("stop_all_routines", "")]
	public static void StopAllRoutines()
	{
		foreach (var character in GameTurnManager.Instance.GetLevelCharacters())
		{
			character.Routines.StopAllRoutines();
		}
	}

	[ConsoleMethod("kill_all", "")]
	public static void KillAll()
	{
		foreach (var character in GameTurnManager.Instance.GetLevelCharacters())
		{
			if (!character.InParty() && character.IsCharacterRevealed()  && !character.IsDead() && character.IsEnemyToPlayer())
				character.TryKill();
		}
	}

	[ConsoleMethod("kill_range", "")]
	public static void KillRange(float range)
	{
		var center = CameraPivot.Instance.GetFocusPosition();
		foreach (var character in CharacterEntity.AllCharacters)
		{
			if (!character.IsDead() && character.IsEnemyToPlayer())
			{
				var dist = Vector3.Distance(character.GetPosition(), center);
				if (dist <= range)
				{
					character.TryKill();
				}
			}
		}
	}

	[ConsoleMethod("heal", "")]
	public static void Heal(int amount= 0)
	{
		if(CharacterSelection.TryGetSelectedCharacter(out CharacterEntity character))
			character.Heal(amount);
	}
	
	[ConsoleMethod("heal_any", "")]
	public static void HealAny(string objectName, int amount = 0)
	{
		foreach (var character in CharacterEntity.AllCharacters)
		{
			if(character.name.StartsWith(objectName))
				character.Heal(amount);
		}
	}

	[ConsoleMethod("rest", "")]
	public static void Rest()
	{
		if(CharacterSelection.TryGetSelectedCharacter(out CharacterEntity character))
			character.Rest();
	}

	[ConsoleMethod("use_all_actions", "")]
	public static void UseAllActions(int value)
	{
		if (value == 0) return;
		if (value == 1)
		{
			if (CharacterSelection.TryGetSelectedCharacter(out CharacterEntity partyChar))
				partyChar.UseAllActions();
		}
		else
		{
			foreach(var partyChar in CharacterEntity.GetPartyCharacters())
				partyChar.UseAllActions();
		}
	}

	[ConsoleMethod("tp", "")]
	public static void Teleport() => Teleport(0);

	[ConsoleMethod("tp_all", "")]
	public static void Teleport_All()
	{
		var partyChars = CharacterEntity.GetPartyCharacters();
		var result = GameInput.Instance.CursorRaycast(out var hit);
		if (result == GameInput.CursorRaycastResult_Navigation)
		{
			for (int i = 0; i < partyChars.Length; i++)
			{
				partyChars[i].Teleport(hit.point + Quaternion.Euler(0, i * 360f / partyChars.Length, 0) * Vector3.forward * partyChars[i].GetRadius() * 2, true);
			}
		}
	}
	
	[ConsoleMethod("teleport", "")]
	public static void Teleport(int value)
	{
		if (CharacterSelection.TryGetSelectedCharacter(out CharacterEntity partyChar))
		{
			var result = GameInput.Instance.CursorRaycast(out var hit);
			if (result == GameInput.CursorRaycastResult_Navigation)
			{
				partyChar.Teleport(hit.point, value > 0);
			}
		}
	}

	[ConsoleMethod("explore", "")]
	public static void Explore()
	{
		foreach (var room in RoomTrigger.activeRooms.ToArray())
		{
			Debug.Log("Explore: " + room.name);
			room.Explore();
		}
	}

	[ConsoleMethod("roll_dices", "")]
	public static void RollDices(int count)
	{
		DicePool.RollNewDices(count);
	}

	[ConsoleMethod("add_roll_dices", "")]
	public static void AddRollDices(int count)
	{
		DiceLauncher.AllowedDiceRolls += count;
	}
	
	

	[ConsoleMethod("set_next_dice", "")]
	public static void SetNextDiceResult(int value)
	{
		DicePool.SetNextDiceResult(value);
	}

	[ConsoleMethod("quit_game", "")]
	public static void QuitGame()
	{
		Application.Quit();
		#if UNITY_EDITOR
		UnityEditor.EditorApplication.isPlaying = false;
#endif
	}

	[ConsoleMethod("hard_reset", "")]
	public static void ResetGame()
	{
		SceneManager.LoadScene(0);
	}

	[ConsoleMethod("save_and_quit", "")]
	public static void SaveAndQuit(bool toFile)
	{
		GameSave.Current.SaveGame();
		if(toFile) GameSave.Current.SaveToFile();
		ResetGame();
	}

	[ConsoleMethod("travel_save", "")]
	public static void TravelSave(int value)
	{
		Debug.Log("travel_save=" + (LevelTransition.noSave = value == 0));
	}

	[ConsoleMethod("open_save_folder", "")]
	public static void OpenSaveFolder()
	{
		Application.OpenURL("file://" + GameSave.folderPath);
	}
 
	[ConsoleMethod("dtset", "")]
	public static void DtSet(float value)
	{
		Time.timeScale = Mathf.Clamp(value, 0.1f, 10.0f);
	}

	[ConsoleMethod("give", "")]
	public static void GiveItem(string itemName)
	{
		var itemData = Resources.LoadAll<ItemData>(Consts.ResPath_Items)
			.FirstOrDefault(i => i.name == itemName);

		if (itemData == null)
		{
			Debug.LogWarning("Item not found: " + itemName);
			return;
		}

		if (!CharacterSelection.TryGetSelectedCharacter(out var selectedCharacter))
		{
			Debug.LogWarning("No selected character");
			return;
		}

		if (!selectedCharacter.TryGetComponent(out Inventory inventory))
		{
			Debug.LogWarning("Selected character " + selectedCharacter + " has no inventory");
			return;
		}
		
		itemData = itemData.Duplicate();
		itemData.SetMaxQuantity();

		if (!inventory.TryAddItem(itemData))
		{
			Debug.LogWarning("Selected character " + selectedCharacter + " inventory full");
			Destroy(itemData);
			return;
		}
		
		Debug.Log("Item added to inventory: " + itemData + " > " + inventory);
	}
	
	[ConsoleMethod("log", "")]
	public static void Log(string message)
	{
		GameCanvas.Instance.gameLog.AppendLine(message);
	}

	[ConsoleMethod("no_detection", "")]
	public static void NoDetection(int value)
	{
		CharacterDetection.forceNoDetection = value > 0;   
		Debug.Log("no_detection " + value);
		if (value < 0)
		{
			foreach (var partyChar in CharacterEntity.GetPartyCharacters())
			{
				foreach (var other in CharacterEntity.AllCharacters)
				{
					if (other.InParty() || other.IsDead() || !other.IsCharacterRevealed()) continue;
					other.TryGetComponent(out CharacterDetection characterDetection);
					if (!characterDetection) continue;
					characterDetection.SetCharacterDetected(partyChar, true);
				}
			}
		}
	}

	[ConsoleMethod("party_travel", "")]
	public static void PartyTravel(int level, int playerStart = 0, int saveToFile = 0)
	{
		GameTurnManager.Instance.PartyTravel(level, playerStart, saveToFile > 0);
	}
	
	#region DEBUG

	/*[ConsoleMethod("debug_all", "")]
	public static void Debug_All(int value)
	{
		_DebugAgent(value);
		_DebugAnim(value);
		_DebugBrains(value);
		_DebugBrains(value);
		_DebugCamera(value);
		_DebugDetection(value);
		_DebugFollows(value);
		_DebugInput(value);
		_DebugNav(value);
		_DebugRoutines(value);
		_DebugTriggers(value);
		_DebugGtm(value);
	}*/
	
	[ConsoleMethod("debug_props", "")]
	public static void _DebugProps(int value)
	{
		Debug.Log("debug_props=" + (PropComponent.debugMode = value));
	}

	[ConsoleMethod("debug_noise", "")]
	public static void _DebugNoise(int value)
	{
		Debug.Log("debug_noise=" + (NoiseTrigger.debugMode = value));
	}
	

	[ConsoleMethod("debug_save", "")]
	public static void _DebugSave(int value)
	{
		Debug.Log("debug_save=" + (GameSave.debugMode = value));
	}

	[ConsoleMethod("debug_rooms", "")]
	public static void _DebugRooms(int value)
	{
		Debug.Log("debug_script=" + (RoomTrigger.debugMode = value));
	}

	[ConsoleMethod("debug_inventory", "")]
	public static void _DebugInventory(int value)
	{
		Debug.Log("debug_inventory=" + (Inventory.debugMode = value));
	}

	[ConsoleMethod("debug_gtm", "")]
	public static void _DebugGtm(int value)
	{
		Debug.Log("debug_gtm=" + (GameTurnManager.debugMode = value));
	}

	[ConsoleMethod("debug_stats", "")]
	public static void _DebugStats(int value)
	{
		Debug.Log("debug_stats=" + (CharacterEntity.debugStats= value));
	}

	[ConsoleMethod("debug_aim", "")]
	public static void _DebugAim(int value)
	{
		Debug.Log("debug_aim=" + (CharacterEntity.debugAim= value));
	}

	[ConsoleMethod("debug_dices", "")]
	public static void _DebugDices(int value)
	{
		Debug.Log("debug_dices=" + (DicePool.debugMode= value));
	}

	[ConsoleMethod("debug_anim", "")]
	public static void _DebugAnim(int value)
	{
		Debug.Log("debug_anim=" + (CharacterAnimation.debugMode = value));
	}

	[ConsoleMethod("debug_routines", "")]
	public static void _DebugRoutines(int value)
	{
		Debug.Log("debug_routines=" + (CharacterRoutines.debugMode = value));
	}

	[ConsoleMethod("debug_fsm", "")]
	public static void _DebugFsm(int value)
	{
		Debug.Log("debug_fsm=" + (CharacterStateMachine.debugMode = value));
	}

	[ConsoleMethod("debug_flow", "")]
	public static void _DebugFlow(int value)
	{
		Debug.Log("debug_flow=" + (GameFlow.debugMode = value));
	}
	
	[ConsoleMethod("debug_input", "")]
	public static void _DebugInput(int value)
	{
		Debug.Log("debug_input=" + (GameInput.debugMode = value));
	}
	
	[ConsoleMethod("debug_follows", "")]
	public static void _DebugFollows(int value)
	{
		Debug.Log("debug_follows=" + (CharacterFollows.debugMode = value));
	}
	
	[ConsoleMethod("debug_camera", "")]
	public static void _DebugCamera(int value)
	{
		Debug.Log("debug_camera=" + (CameraPivot.debugMode = value));
	}
	
	[ConsoleMethod("debug_agent", "")]
	public static void _DebugAgent(int value)
	{
		Debug.Log("debug_agent=" + (CharacterAgent.debugMode = value));
	}
	
	[ConsoleMethod("debug_detection", "")]
	public static void _DebugDetection(int value)
	{
		Debug.Log("debug_detection=" + (CharacterDetection.debugMode = value));
	}

	[ConsoleMethod("debug_brains", "")]
	public static void _DebugBrains(int value)
	{
		Debug.Log("debug_brains=" + (CharacterBrain.debugMode = value));
	}

	[ConsoleMethod("debug_triggers", "")]
	public static void _DebugTriggers(int value)
	{
		Debug.Log("debug_triggers=" + (CharacterTrigger.debugMode = value));
	}
	
	[ConsoleMethod("debug_nav", "")]
	public static void _DebugNav(int value)
	{
		Debug.Log("debug_nav=" + (NavmeshRebuilder.debugMode = value));
	}
	
	[ConsoleMethod("debug_roofs", "0/1: log des SphereCast du CameraTrigger ; liste toujours les RoofRenderer (layer, blend, mat, collider)")]
	public static void _DebugRoofs(int value)
	{
		CameraTrigger.debugMode = value;
		RoofRenderer.debugMode = Mathf.Max(value, RoofRenderer.debugMode);
		var sb = "debug_roofs=" + value + " | " + RoofRenderer.allInstances.Count + " RoofRenderer :";
		foreach (var r in RoofRenderer.allInstances)
		{
			if (!r) continue;
			sb += "\n> " + r.name
				+ " layer=" + r.gameObject.layer + " (18=Roof attendu)"
				+ " blend=" + r.CurrentBlend.ToString("N2") + "->" + r.TargetBlend.ToString("N2")
				+ " mat=" + (r.SharedMaterial ? r.SharedMaterial.name + "/" + r.SharedMaterial.shader.name : "null")
				+ " collider=" + (r.GetComponent<Collider>() ? "oui" : "NON")
				+ " actif=" + r.isActiveAndEnabled;
		}
		Debug.Log(sb);
	}
	
	#endregion

	public TextAsset batchCommands;
	public List<string> executeAtStart = new List<string>();
	
	private void Start()
	{
		if(batchCommands)
			executeAtStart.AddRange(batchCommands.text.Replace('\r', '\n').Split('\n'));

		int i = 0;
		while(i < executeAtStart.Count)
		{
			if (string.IsNullOrWhiteSpace(executeAtStart[i]) || executeAtStart[i].StartsWith("#") || executeAtStart[i].StartsWith("//"))
			{
				executeAtStart.RemoveAt(i);
				continue;
			}
			
			DebugLogConsole.ExecuteCommand(executeAtStart[i++]);
		}
	}
}