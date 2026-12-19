using UnityEditor;
using UnityEngine;

/// <summary>
/// Menu "Game/Animations/Migrate Character Prefabs to AnimationProfiles" :
/// pour chaque prefab de personnage, génère un AnimationProfile depuis les valeurs EFFECTIVES
/// du composant CharacterAnimation (overrides de PrefabInstance inclus), puis assigne ce profil
/// au composant. Les anciens champs sérialisés restent en fallback si aucun profil n'est assigné.
/// </summary>
public static class MigrateAnimationProfiles
{
	private const string PrefabsFolder = "Assets/_Game_/Prefabs/Characters";
	private const string ProfilesFolder = "Assets/_Game_/Resources/AnimationProfiles";

	[MenuItem("Game/Animations/Migrate Character Prefabs to AnimationProfiles")]
	public static void Migrate()
	{
		if (!AssetDatabase.IsValidFolder(ProfilesFolder))
		{
			AssetDatabase.CreateFolder("Assets/_Game_/Resources", "AnimationProfiles");
		}

		var guids = AssetDatabase.FindAssets("t:Prefab", new[] { PrefabsFolder });
		var count = 0;
		foreach (var guid in guids)
		{
			var path = AssetDatabase.GUIDToAssetPath(guid);
			var root = PrefabUtility.LoadPrefabContents(path);
			try
			{
				var anim = root.GetComponentInChildren<CharacterAnimation>(true);
				if (anim == null) continue;

				var animSo = new SerializedObject(anim);
				var profilePath = ProfilesFolder + "/Profile_" + root.name + ".asset";
				var profile = AssetDatabase.LoadAssetAtPath<AnimationProfile>(profilePath);
				if (profile == null)
				{
					profile = ScriptableObject.CreateInstance<AnimationProfile>();
					AssetDatabase.CreateAsset(profile, profilePath);
				}

				FillProfile(profile, animSo);
				EditorUtility.SetDirty(profile);

				animSo.Update();
				animSo.FindProperty("profile").objectReferenceValue = profile;
				animSo.ApplyModifiedPropertiesWithoutUndo();

				PrefabUtility.SaveAsPrefabAsset(root, path);
				count++;
				Debug.Log("MigrateAnimationProfiles: " + path + " -> " + profilePath);
			}
			finally
			{
				PrefabUtility.UnloadPrefabContents(root);
			}
		}
		AssetDatabase.SaveAssets();
		AssetDatabase.Refresh();
		Debug.Log("MigrateAnimationProfiles: " + count + " prefab(s) migrés, profils dans " + ProfilesFolder);
	}

	private static string Str(SerializedObject so, string path)
	{
		var p = so.FindProperty(path);
		return p == null ? "" : p.stringValue;
	}

	private static void FillProfile(AnimationProfile profile, SerializedObject animSo)
	{
		profile.useRpgPackDriver = animSo.FindProperty("rpgAnimationHandler").objectReferenceValue != null;

		var animator = animSo.FindProperty("animator").objectReferenceValue as Animator;
		profile.animatorController = animator ? animator.runtimeAnimatorController : null;

		profile.movingBool = Str(animSo, "parameters.moving");
		profile.velocityXFloat = Str(animSo, "parameters.velocityX");
		profile.velocityZFloat = Str(animSo, "parameters.velocityZ");
		profile.runTrigger = Str(animSo, "parameters.runTrigger");
		profile.attackTrigger = Str(animSo, "parameters.attackTrigger");
		profile.getHitTrigger = Str(animSo, "parameters.getHitTrigger");
		profile.deathTrigger = Str(animSo, "parameters.deathTrigger");
		profile.reviveTrigger = Str(animSo, "parameters.reviveTrigger");
		profile.detectEnemyTrigger = Str(animSo, "parameters.detectEnemyTrigger");
		profile.switchOnTrigger = Str(animSo, "parameters.switchOnTrigger");
		profile.switchOffTrigger = Str(animSo, "parameters.switchOffTrigger");
		profile.instantSwitchTrigger = Str(animSo, "parameters.instantSwitchTrigger");

		profile.velocityScale = animSo.FindProperty("velocityScale").floatValue;
		profile.switchWeaponExtraTime = animSo.FindProperty("switchWeaponExtraTime").floatValue;
		profile.waitToRelaxTime = animSo.FindProperty("waitToRelaxTime").floatValue;
		profile.itemUsedTime = animSo.FindProperty("itemUsedTime").floatValue;
		profile.reloadAnimDuration = animSo.FindProperty("reloadAnimDuration").floatValue;
		profile.shouldSwitchWeaponWhenDamaged = animSo.FindProperty("shouldSwitchWeaponWhenDamaged").boolValue;

		var eventTypes = animSo.FindProperty("eventTypes");
		profile.eventTypes.Clear();
		for (var i = 0; i < eventTypes.arraySize; i++)
		{
			profile.eventTypes.Add((CharacterAnimation.EventType)eventTypes.GetArrayElementAtIndex(i).enumValueIndex);
		}
	}
}
