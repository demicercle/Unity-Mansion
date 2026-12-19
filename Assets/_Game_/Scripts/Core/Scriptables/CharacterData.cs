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
	public int attributePoints;

	public int GetAttributeValue(CharacterAttribute attribute)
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

	public void AddAttributeValue(CharacterAttribute attribute)
	{
		SetAttributeValue(attribute, GetAttributeValue(attribute) + 1);
	}

	public void SetAttributeValue(CharacterAttribute attribute, int value)
	{
		switch (attribute)
		{
			case  CharacterAttribute.Strong: strong = Mathf.Clamp(value, -1, 5); break;
			case  CharacterAttribute.Swift: swift = Mathf.Clamp(value, -1, 5); break;
			case  CharacterAttribute.Smart: smart = Mathf.Clamp(value, -1, 5); break;
			case  CharacterAttribute.Solid: solid = Mathf.Clamp(value, -1, 5); break;
			case  CharacterAttribute.Special: special = Mathf.Clamp(value, -1, 5); break;
		}
	}
	
	[Header("Experience")] 
	[SerializeField] private int experiencePoints = 0;

	public void AddXP(int value, bool lastHit, bool scaleWithSmart = true)
	{
		experiencePoints += Mathf.RoundToInt(value * (1 + (scaleWithSmart ? smart : 0) * 0.05f) * (lastHit ? 1.5f : 1.0f));
	}

	public int GetXP() => experiencePoints;

	public void SetXP(int newValue) => experiencePoints = newValue;
	
	[Header("Actions")]
	[SerializeField] private int maxActions = 1;
	public int GetMaxActions() => maxActions;
	[SerializeField] private float maxMovePoints = 3.0f;
	public float GetMaxMovePoints() => maxMovePoints + GetAttributeValue(CharacterAttribute.Swift);
	public float GetRunActionExtraMovePoints() => GetMaxMovePoints();
	[SerializeField] private bool canDodge = true;
	public bool CanDodge() => canDodge;
	[SerializeField] private int dodgeChance = 0;
	public int GetDodgeChance() => dodgeChance;
	
	[Range(0f, 1f)] [SerializeField] private float stealthValue = 0.09f;
	public float GetStealthValue() => stealthValue * (GetAttributeValue(CharacterAttribute.Swift) + 1);


	[Header("Health")] 
	[Range(1, 20)] [SerializeField] private int maxHealth;
	public int GetMaxHealth() => maxHealth + GetAttributeValue(CharacterAttribute.Solid);
}