using System;
using UnityEngine;

public class CharacterStats : MonoBehaviour
{
    [System.Serializable]
    public struct Row
    {
        public TMPro.TMP_Text label;
        public TMPro.TMP_Text value;

        public void Setup(string _label, string _value)
        {
            label.text = _label;
            value.text = _value;
        }

        public void Rename(string suffix)
        {
            if(label) label.name = "Label (" + suffix + ")";
            if(value) value.name = "Value (" + suffix + ")";
        }
    }

    public Row hitChance;
    public Row dodgeChance;
    public Row stealth;
    public Row damage;
    public Row movePoint;
    public Row maxHealth;

    public void Setup(CharacterEntity entity)
    {
        hitChance.Setup("Hit Chance", entity.GetHitChance().ToString());
        dodgeChance.Setup("Dodge Chance", entity.GetDodgeChance().ToString());
        stealth.Setup("Stealth", Mathf.RoundToInt(entity.GetStealth() * 100).ToString() + "%");
        damage.Setup("Damage", entity.GetDamageMin() + "-" + entity.GetDamageMax());
        movePoint.Setup("Move points", entity.GetMaxMovePoints().ToString());
        maxHealth.Setup("Max health", entity.GetMaxHealth().ToString());
    }

    /*private void OnDrawGizmosSelected()
    {
        hitChance.Rename("hitChance");
        dodgeChance.Rename("dodgeChance");
        stealth.Rename("stealth");
        damage.Rename("damage");
        movePoint.Rename("movePoint");
        maxHealth.Rename("maxHealth");
    }*/

    private void Awake()
    {
        CharacterSelection.selectionChanged += SelectionChanged;
    }

    private void OnDestroy()
    {
        CharacterSelection.selectionChanged -= SelectionChanged;
    }

    private void SelectionChanged()
    {
        if (CharacterSelection.TryGetSelectedCharacter(out var selectedChar))
        {
            gameObject.SetActive(true);
            Setup(selectedChar);
        }
        else
        {
            gameObject.SetActive(false);
        }
    }
}
