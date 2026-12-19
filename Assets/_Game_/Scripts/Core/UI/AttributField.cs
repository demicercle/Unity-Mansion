using System;
using UnityEngine;
using UnityEngine.UI;

public class AttributeField : MonoBehaviour
{
    [SerializeField] private TMPro.TMP_Text label;
    [SerializeField] private TMPro.TMP_Text value;
    [SerializeField] private Button buttonAdd;

    private System.Action clickCallback;

    public void Setup(CharacterEntity _entity, CharacterAttribute attribute)
    {
        Setup(attribute.ToString().ToUpper(), _entity.GetAttributeValue(attribute), _entity.HasAttributePoints(), () => _entity.AddAttributeValue(attribute));
    }
    
    private void Setup(string _label, int _value, bool _btnVisible, System.Action _clickCallback)
    {
        label.text = _label;
        value.text = (_value < 0 ? "-" : "+") + Mathf.Abs(_value);
        buttonAdd.gameObject.SetActive(_btnVisible);
        clickCallback = _clickCallback;
    }

    private void Awake()
    {
        buttonAdd.onClick.AddListener(OnClickAdd);
    }

    private void OnDestroy()
    {
        buttonAdd.onClick.RemoveListener(OnClickAdd);
    }

    private void OnClickAdd()
    {
        clickCallback?.Invoke();
    }
}
