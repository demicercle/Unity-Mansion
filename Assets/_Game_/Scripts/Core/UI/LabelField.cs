using UnityEngine;

public class LabelField : MonoBehaviour
{
    [SerializeField] private TMPro.TMP_Text label;
    [SerializeField] private TMPro.TMP_Text value;

    public void Setup(string _label, string _value)
    {
        label.text = _label;
        value.text = _value;
    }
}
