using System;
using System.Text.RegularExpressions;
using UnityEngine;


[CreateAssetMenu(fileName = "CharacterData", menuName = "CharacterData", order = 0)]
public class CharacterData : ScriptableObject
{
	public static readonly string[] AttributeNames = { "Strong", "Swift", "Smart", "Solid", "Special" };

	public static readonly string[] SkillNames =
	{
		"Armes de mêlée", "Armes de poing", "Armes d'épaule", "Armes lourdes", "Esquive", "Discrétion", "Mécanique",
		"Médecine", "Eloquence", "Connaissances", "Perception", "Esotérisme"
	};

	[Header("Profile")]
	[SerializeField] private string displayName;
	public string GetDisplayName() => displayName;
	[SerializeField] private Texture2D portraitTexture;
	public Texture2D GetPortrait() => portraitTexture;
	[SerializeField] private CharacterFaction faction;
	public CharacterFaction GetFaction() => faction;
	
	[Header("Actions")]
	[SerializeField] private int maxActions = 1;
	public int GetMaxActions() => maxActions;
	[SerializeField] private float maxMovePoints = 3.0f;
	public float GetMaxMovePoints() => maxMovePoints;
	[SerializeField] private float runActionExtraMovePoints = 3.0f;
	public float GetRunActionExtraMovePoints() => runActionExtraMovePoints;
	[Range(1, 20)] [SerializeField] private int dodgeChance = 10;
	public int GetDodgeChance() => dodgeChance;
	
	[Range(0f, 1f)] [SerializeField] private float stealthValue = 0.33f;
	public float GetStealthValue() => stealthValue;


	[Header("Health")] 
	[Range(1, 99)] [SerializeField] private int maxHealth;
	public int GetMaxHealth() => maxHealth;

	[Header("Attributs")]
	[Range(-1, 5)] public int Strong = 0;
	[Range(-1, 5)] public int Swift = 0;
	[Range(-1, 5)] public int Smart = 0;
	[Range(-1, 5)] public int Solid = 0;
	[Range(-1, 5)] public int Special = 0;

	[Header("Compétences")]
	[Range(-1, 5)] public int MeleeWeapon = 0;
	[Range(-1, 5)] public int HandWeapon = 0;
	[Range(-1, 5)] public int ShoulderWeapon = 0;
	[Range(-1, 5)] public int HeavyWeapon = 0;
	[Range(-1, 5)] public int Discretion = 0;
	[Range(-1, 5)] public int Dodge = 0;
	[Range(-1, 5)] public int Mecanique = 0;
	[Range(-1, 5)] public int Medecine = 0;
	[Range(-1, 5)] public int Eloquence = 0;
	[Range(-1, 5)] public int Connaissances = 0;
	[Range(-1, 5)] public int Perception = 0;
	[Range(-1, 5)] public int Esoterisme = 0;

	[Tooltip("Fichier json (TextAsset) utilisé pour remplir les attributs / compétences")]
	public TextAsset jsonFile;

	[SerializeField] private int karma;
	public int GetKarma() => karma;
	[Range(0f, 1f)] [SerializeField] private float xpBonus;
	public float GetXPBonus() => xpBonus;

	public int GetAttribute(int index)
	{
		switch (index)
		{
			case 0: return Strong;
			case 1: return Swift;
			case 2: return Smart;
			case 3: return Solid;
			case 4: return Special;
			default: return 0;
		}
	}

	public int GetSkill(int index)
	{
		switch (index)
		{
			case 0: return MeleeWeapon;
			case 1: return HandWeapon;
			case 2: return ShoulderWeapon;
			case 3: return Discretion;
			case 4: return Dodge;
			case 5: return Mecanique;
			case 6: return Medecine;
			case 7: return Eloquence;
			case 8: return Connaissances;
			case 9: return HeavyWeapon;
			case 10: return Perception;
			case 11: return Esoterisme;
			default: return 0;
		}
	}

	public void RecalculateStats()
	{
		maxHealth = 7 + Solid;
		maxMovePoints = 7 + Swift;
		stealthValue = (2 + Swift + Discretion) * 0.05f;
		dodgeChance = 3 + Swift + Dodge;
		xpBonus = Smart * 0.05f;
		karma = Special;
	}

	private void OnEnable()
	{
		if (jsonFile) LoadFromJson(jsonFile);
	}

	[ContextMenu("Load From Json")]
	public void LoadFromJsonContextMenu()
	{
		if (jsonFile) LoadFromJson(jsonFile);
	}

	public void LoadFromJson(TextAsset json)
	{
		if (!json) return;
		ApplyJsonText(json.text);
	}

	public void ApplyJsonText(string json)
	{
		if (string.IsNullOrEmpty(json)) return;

		ApplySection(json, "attributs", SetAttribute);
		ApplySection(json, "competences", SetSkill);
	}

	private delegate void SetValue(string key, int value);

	private static void ApplySection(string json, string section, SetValue setter)
	{
		var m = Regex.Match(json, "\"" + section + "\"\\s*:\\s*\\{([^}]*)\\}");
		if (!m.Success) return;
		foreach (Match kv in Regex.Matches(m.Groups[1].Value, "\"([^\"]+)\"\\s*:\\s*(-?\\d+)"))
		{
			setter(kv.Groups[1].Value, int.Parse(kv.Groups[2].Value));
		}
	}

	private void SetAttribute(string key, int value)
	{
		switch (key)
		{
			case "Strong": Strong = value; break;
			case "Swift": Swift = value; break;
			case "Smart": Smart = value; break;
			case "Solid": Solid = value; break;
			case "Special": Special = value; break;
		}
	}

	private void SetSkill(string key, int value)
	{
		switch (key)
		{
			case "Armes de mêlée": MeleeWeapon = value; break;
			case "Armes de poing": HandWeapon = value; break;
			case "Armes d'épaule": ShoulderWeapon = value; break;
			case "Discrétion": Discretion = value; break;
			case "Esquive": Dodge = value; break;
			case "Mécanique": Mecanique = value; break;
			case "Médecine": Medecine = value; break;
			case "Eloquence": Eloquence = value; break;
			case "Connaissances": Connaissances = value; break;
			case "Armes lourdes": HeavyWeapon = value; break;
			case "Perception": Perception = value; break;
			case "Esotérisme": Esoterisme = value; break;
		}
	}
}
