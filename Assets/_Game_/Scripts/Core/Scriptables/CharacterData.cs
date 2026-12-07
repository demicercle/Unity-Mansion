using System;
using UnityEngine;

public enum CharacterAttribute
{
	Strong,
	Swift,
	Smart,
	Solid,
	Special
}

[CreateAssetMenu(fileName = "CharacterData", menuName = "CharacterData", order = 0)]
public class CharacterData : ScriptableObject
{
	[Header("Profile")]
	[SerializeField] private string displayName;
	public string GetDisplayName() => displayName;
	[SerializeField] private Texture2D portraitTexture;
	public Texture2D GetPortrait() => portraitTexture;
	[SerializeField] private CharacterFaction faction;
	public CharacterFaction GetFaction() => faction;

	[Header("Attributes")] 
	[Range(-1, 5)] public int strong;
	[Range(-1, 5)] public int swift;
	[Range(-1, 5)] public int smart;
	[Range(-1, 5)] public int solid;
	[Range(-1, 5)] public int special;
	public int remainingPoints;

	public int GetAttribute(CharacterAttribute attribute)
	{
		switch (attribute)
		{
			case CharacterAttribute.Strong: return strong;
			case CharacterAttribute.Swift: return swift;
			case CharacterAttribute.Smart: return smart;
			case CharacterAttribute.Solid: return solid;
			case CharacterAttribute.Special: return special;
			default: return default;
		}
	}

	public void AddAttribute(CharacterAttribute attribute)
	{
		if (remainingPoints > 0)
		{
			remainingPoints -= 1;
			switch (attribute)
			{
				case CharacterAttribute.Strong: strong += 1; break;
				case CharacterAttribute.Swift: swift += 1; break;
				case CharacterAttribute.Smart: smart += 1; break;
				case CharacterAttribute.Solid: solid += 1; break;
				case CharacterAttribute.Special: special += 1; break;
			}
		}
	}
	
	[Header("Actions")]
	[SerializeField] private int maxActions = 1;
	public int GetMaxActions() => maxActions;
	[SerializeField] private float maxMovePoints = 3.0f;
	public float GetMaxMovePoints() => maxMovePoints + GetAttribute(CharacterAttribute.Swift);
	public float GetRunActionExtraMovePoints() => GetMaxMovePoints();
	[Range(1, 20)] [SerializeField] private int dodgeChance = 10;
	public int GetDodgeChance() => dodgeChance;
	
	[Range(0f, 1f)] [SerializeField] private float stealthValue = 0.09f;
	public float GetStealthValue() => stealthValue * (GetAttribute(CharacterAttribute.Swift) + 1);


	[Header("Health")] 
	[Range(1, 20)] [SerializeField] private int maxHealth;
	public int GetMaxHealth() => maxHealth + GetAttribute(CharacterAttribute.Solid);
}