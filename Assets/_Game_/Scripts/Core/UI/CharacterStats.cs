using System;
using UnityEngine;
using UnityEngine.UI;


public class CharacterStats : MonoBehaviour
{
    [Header("Attributes")]
    [SerializeField] private AttributeField attStrong;
    [SerializeField] private AttributeField attSwift;
    [SerializeField] private AttributeField attSmart;
    [SerializeField] private AttributeField attSolid;
    [SerializeField] private AttributeField attSpecial;
    
    [Header("Stats")]
    [SerializeField] private LabelField attPoints;
    [SerializeField] private  LabelField hitChance;
    [SerializeField] private  LabelField dodgeChance;
    [SerializeField] private  LabelField stealth;
    [SerializeField] private  LabelField damage;
    [SerializeField] private  LabelField movePoint;
    [SerializeField] private  LabelField maxHealth;

    [Header("Experience")]
    [SerializeField] private LabelField level;
    [SerializeField] private LabelField experience;
    [SerializeField] private Image progressFill;

    private CharacterEntity _lastChar;
    
    public void Setup(CharacterEntity entity)
    {
        if (_lastChar)
        {
            _lastChar.onStatsChanged -= SelectionChanged;
        }

        hitChance.Setup("Hit Chance", LabelInt(entity.GetHitChance() - 10));
        dodgeChance.Setup("Dodge Chance", LabelInt(entity.GetDodgeChance() - 10));
        stealth.Setup("Stealth", Mathf.RoundToInt(entity.GetStealth() * 100).ToString() + "%");
        damage.Setup("Damage", entity.GetDamageMin() + "-" + entity.GetDamageMax());
        movePoint.Setup("Move points", entity.GetMaxMovePoints().ToString());
        maxHealth.Setup("Max health", entity.GetMaxHealth().ToString());
        
        attPoints.Setup("Points:", entity.GetAttributePoints().ToString());
        
        attStrong.Setup(entity, CharacterAttribute.Strong);
        attSmart.Setup(entity, CharacterAttribute.Smart);
        attSolid.Setup(entity, CharacterAttribute.Solid);
        attSwift.Setup(entity, CharacterAttribute.Swift);
        attSpecial.Setup(entity, CharacterAttribute.Special);
        
        level.Setup("Level", entity.GetLevel().ToString());
        experience.Setup("Exp.", entity.GetXP() + " / " + entity.GetNextLevelXP());
        progressFill.fillAmount = entity.GetXPProgress();
        
        _lastChar = entity;
        _lastChar.onStatsChanged += SelectionChanged;
    }

    private string LabelInt(int value)
    {
        return (value >= 0 ? "+" : "-") + Mathf.Abs(value);
    }
    
    private void Awake()
    {
        CharacterSelection.selectionChanged += SelectionChanged;
        Inventory.onAnyInventoryChanged += OnAnyInventoryChanged;
    }

    private void OnDestroy()
    {
        CharacterSelection.selectionChanged -= SelectionChanged;
        Inventory.onAnyInventoryChanged -= OnAnyInventoryChanged;
    }

    private void OnAnyInventoryChanged(Inventory inv)
    {
        SelectionChanged();
    }

    private void OnEnable()
    {
        SelectionChanged();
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
