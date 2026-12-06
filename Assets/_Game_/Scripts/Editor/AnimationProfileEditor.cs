using System.Collections.Generic;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

/// <summary>
/// Inspector de AnimationProfile : les champs "nom de paramètre d'animator" deviennent des dropdowns
/// peuplées depuis le contrôleur assigné (animatorController) -> plus de faute de frappe possible.
/// </summary>
[CustomEditor(typeof(AnimationProfile))]
public class AnimationProfileEditor : Editor
{
	private static readonly Regex ActionTriggerPath = new Regex(@"^actions\.Array\.data\[\d+\]\.trigger$");

	private static bool IsParamPath(string path)
	{
		switch (path)
		{
			case "movingBool":
			case "velocityXFloat":
			case "velocityZFloat":
			case "runTrigger":
			case "attackTrigger":
			case "getHitTrigger":
			case "deathTrigger":
			case "reviveTrigger":
			case "detectEnemyTrigger":
			case "switchOnTrigger":
			case "switchOffTrigger":
			case "instantSwitchTrigger":
				return true;
		}
		return ActionTriggerPath.IsMatch(path);
	}

	private static AnimatorControllerParameterType? FilterFor(string path)
	{
		if (path.EndsWith("Bool")) return AnimatorControllerParameterType.Bool;
		if (path.EndsWith("Float")) return AnimatorControllerParameterType.Float;
		if (path.EndsWith("Trigger")) return AnimatorControllerParameterType.Trigger;
		return null;
	}

	private static AnimatorController ControllerOf(SerializedProperty animatorControllerProp)
	{
		var roc = animatorControllerProp.objectReferenceValue as RuntimeAnimatorController;
		if (roc is AnimatorOverrideController overrideController) roc = overrideController.runtimeAnimatorController;
		return roc as AnimatorController;
	}

	public override void OnInspectorGUI()
	{
		serializedObject.Update();
		var controller = ControllerOf(serializedObject.FindProperty("animatorController"));

		var iter = serializedObject.GetIterator();
		while (iter.NextVisible(true))
		{
			if (iter.propertyPath == "m_Script") continue;

			if (iter.propertyType == SerializedPropertyType.String && IsParamPath(iter.propertyPath))
			{
				DrawParamDropdown(iter.Copy(), controller);
			}
			else
			{
				EditorGUILayout.PropertyField(iter, false);
			}
		}
		serializedObject.ApplyModifiedProperties();
	}

	private static void DrawParamDropdown(SerializedProperty prop, AnimatorController controller)
	{
		var options = new List<string> { "(none)" };
		if (controller != null)
		{
			var filter = FilterFor(prop.propertyPath);
			foreach (var p in controller.parameters)
			{
				if (filter == null || p.type == filter.Value)
				{
					options.Add(p.name);
				}
			}
		}

		var current = prop.stringValue;
		var index = options.IndexOf(current);
		if (index < 0)
		{
			if (!string.IsNullOrEmpty(current))
			{
				options.Add(current); // valeur inconnue du contrôleur : on la garde visible
				index = options.Count - 1;
			}
			else
			{
				index = 0;
			}
		}

		EditorGUI.BeginChangeCheck();
		var newIndex = EditorGUILayout.Popup(prop.displayName, index, options.ToArray());
		if (EditorGUI.EndChangeCheck())
		{
			prop.stringValue = newIndex == 0 ? "" : options[newIndex];
		}
	}
}
