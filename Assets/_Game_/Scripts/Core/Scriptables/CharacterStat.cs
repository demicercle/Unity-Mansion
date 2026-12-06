using System.Text.RegularExpressions;
using UnityEngine;

[CreateAssetMenu(fileName = "CharacterStat", menuName = "CharacterStat", order = 0)]
public class CharacterStat : ScriptableObject
{
	public static readonly string[] AttributeNames = { "Strong", "Swift", "Smart", "Solid", "Special" };

	public static readonly string[] SkillNames =
	{
		"Armes de mêlée", "Armes de poing", "Armes d'épaule", "Armes lourdes", "Esquive", "Discrétion", "Mécanique",
		"Médecine", "Eloquence", "Connaissances", "Perception", "Esotérisme"
	};

	public string characterName;
	public string sexe;
	[Tooltip("Fichier json (TextAsset) utilisé pour remplir les attributs / compétences")]
	public TextAsset jsonFile;

	[Header("Attributs")]
	public int Strong;
	public int Swift;
	public int Smart;
	public int Solid;
	public int Special;

	[Header("Compétences")]
	public int MeleeWeapon;
	public int HandWeapon;
	public int ShoulderWeapon;
	public int HeavyWeapon;
	public int Discretion;
	public int Dodge;
	public int Mecanique;
	public int Medecine;
	public int Eloquence;
	public int Connaissances;
	public int Perception;
	public int Esoterisme;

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

		var nom = Regex.Match(json, "\"nom\"\\s*:\\s*\"([^\"]*)\"");
		if (nom.Success) characterName = nom.Groups[1].Value;
		var sexeMatch = Regex.Match(json, "\"sexe\"\\s*:\\s*\"([^\"]*)\"");
		if (sexeMatch.Success) sexe = sexeMatch.Groups[1].Value;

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
