using System;
using UnityEngine;
using UnityEngine.UI;

public class KarmaGauge : MonoBehaviour
{
    [SerializeField] private Slider slider;
    [SerializeField] private TMPro.TMP_Text label;

    private int karmaValue;
    private int turnValue;
    
    private void Awake()
    {
        GameTurnManager.Instance.Flow.onPhaseChanged += OnPhaseChanged;
    }

    private void OnPhaseChanged(GamePhase arg1, GamePhase arg2)
    {
        if (arg2 == GamePhase.CombatEnemyTurn)
        {
            turnValue = -1;
            gameObject.SetActive(true);
        }
        else if (arg2 == GamePhase.CombatPlayerTurn)
        {
            turnValue = 1;
            gameObject.SetActive(true);
        }
        else
        {
            turnValue = 0;
            karmaValue = 0;
            gameObject.SetActive(false);
        }
    }

    private void OnDiceResult(bool success)
    {
        if (!success) // when a dice is rolled, if failed, increase Karma for the current camp (Player or Enemies)
        {
            karmaValue += turnValue;
        }
        else
        {
            karmaValue = 0;
        }

        slider.value = karmaValue;
        label.text = (karmaValue >= 0 ? "+" : "-") + Mathf.Abs(karmaValue);
    }
}
