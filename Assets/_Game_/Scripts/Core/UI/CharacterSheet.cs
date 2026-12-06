using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class CharacterSheet : MonoBehaviour
{
	private Transform attPanel;
	private Transform skillPanel;
	private Transform statsPanel;
	private TMP_Text titleLabel;

	private CharacterEntity currentCharacter;

	private void Awake()
	{
		attPanel = FindDeep(transform, "AttPanel");
		skillPanel = FindDeep(transform, "SkillPanel");
		statsPanel = FindDeep(transform, "StatsPanel");
		var title = FindDeep(transform, "Label");
		if (title) titleLabel = title.GetComponent<TMP_Text>();

		var closeBtn = FindDeep(transform, "CloseBtn");
		if (closeBtn)
		{
			var button = closeBtn.GetComponent<Button>();
			if (button) button.onClick.AddListener(Hide);
		}

		gameObject.SetActive(false);
	}

	private void OnEnable()
	{
		CharacterSelection.selectionChanged += OnSelectionChanged;
	}

	private void OnDisable()
	{
		CharacterSelection.selectionChanged -= OnSelectionChanged;
	}

	private void Update()
	{
		if (gameObject.activeSelf && GameInput.Instance.EscapePressedThisFrame())
		{
			Hide();
		}
	}

	private void OnSelectionChanged()
	{
		if (!gameObject.activeSelf) return;
		if (CharacterSelection.TryGetSelectedCharacter(out var selected) && selected)
		{
			Show(selected);
		}
	}

	public void Show(CharacterEntity character)
	{
		if (!character) return;
		currentCharacter = character;
		Fill(character);
		gameObject.SetActive(true);
	}

	public void Hide()
	{
		gameObject.SetActive(false);
	}

	private void Fill(CharacterEntity character)
	{
		var stat = character.GetCharacterStat();
		if (titleLabel) titleLabel.text = character.GetDisplayName();

		if (stat && attPanel)
		{
			var index = 0;
			foreach (Transform row in attPanel)
			{
				var label = FindText(row, "AttLabel");
				var value = FindText(row, "AttValue");
				if (!label || !value || index >= CharacterStat.AttributeNames.Length) continue;
				label.text = CharacterStat.AttributeNames[index];
				value.text = Circles(stat.GetAttribute(index));
				index++;
			}
		}

		if (stat && skillPanel)
		{
			var index = 0;
			foreach (Transform row in skillPanel)
			{
				var label = FindText(row, "AttLabel");
				var value = FindText(row, "AttValue");
				if (!label || !value || index >= CharacterStat.SkillNames.Length) continue;
				label.text = CharacterStat.SkillNames[index];
				value.text = Circles(stat.GetSkill(index));
				index++;
			}
		}

		if (statsPanel)
		{
			var values = new[]
			{
				character.GetCurrentHealth() + "/" + character.GetMaxHealth(),
				Mathf.RoundToInt(character.GetXPBonus() * 100) + "%",
				character.GetMaxMovePoints().ToString("N0"),
				Mathf.RoundToInt(character.GetStealth() * 100) + "%",
				character.GetDodgeChance().ToString(),
				character.GetKarma().ToString(),
				// TODO character.GetHitChance(), 
				// TODO character.GetWeaponDamageMin() + "-" + character.GetWeaponDamageMax()
			};
			
			var names = new[] { "Health", "XP Bonus", "Movement", "Stealth", "Dodge Chance", "Karma", "Hit Chance", "Damage" };

			var index = 0;
			foreach (Transform row in statsPanel)
			{
				var label = FindText(row, "Label");
				var value = FindText(row, "Value");
				if (!label || !value || index >= names.Length) continue;
				label.text = names[index];
				value.text = values[index];
				index++;
			}
		}
	}

	private static Transform FindDeep(Transform parent, string name)
	{
		foreach (Transform child in parent)
		{
			if (child.name == name) return child;
			var found = FindDeep(child, name);
			if (found) return found;
		}
		return null;
	}

	private static TMP_Text FindText(Transform row, string childName)
	{
		var child = FindDeep(row, childName);
		return child ? child.GetComponent<TMP_Text>() : null;
	}

	private static string Circles(int value)
	{
		var filled = Mathf.Clamp(value, 0, 5);
		return new string('●', filled) + new string('○', 5 - filled) + " " + (value >= 0 ? "+" : "") + value;
	}
}
