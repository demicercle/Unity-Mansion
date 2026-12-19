using System;
using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(Renderer))]
public class RoofRenderer : MonoBehaviour
{
	public static int debugMode { get; set; }
	public static List<RoofRenderer> allInstances = new List<RoofRenderer>();

	[SerializeField] private float tweenSpeed = 3.14f;
	[SerializeField] private List<RoofRenderer> linkedRoofs =  new List<RoofRenderer>();
	
	private new Renderer renderer;
	
	public float CurrentBlend => _currentBlend;
	public float TargetBlend => _targetBlend;
	public Material SharedMaterial => _material;

	public void SetBlend(bool visible)
	{
		_targetBlend = visible ? 1.0f : 0.0f;

		foreach (var linkedRoof in linkedRoofs)
		{
			if (linkedRoof)
				linkedRoof._targetBlend = _targetBlend;
		}
	}
	
	private float _currentBlend, _targetBlend;
	private Material _material;
	private Color _defaultColor;
	private string _colorProperty = "_Color";
	private static Shader _transparentShader; // Custom/RoofTransparent, mis en cache (Shader.Find ne marche en build que si le shader est inclus)

	private void OnEnable()
	{
		if (!allInstances.Contains(this)) allInstances.Add(this);
	}

	private void OnDisable() => allInstances.Remove(this);

	private void Awake()
	{
		renderer = GetComponent<Renderer>();
		_material = Instantiate(renderer.sharedMaterial);
		renderer.sharedMaterial = _material;
		
		// force un shader transparent connu : le shader d'origine (ex. ShaderGraph "FogCubeTransparent")
		// peut ne pas exposer _Color/alpha, ou sa variante transparente peut être strippée en build
		if (_transparentShader == null) _transparentShader = Shader.Find("Custom/RoofTransparent");
		if (_transparentShader && _material.shader != _transparentShader)
		{
			if (debugMode > 0) Debug.Log(this + " swap shader " + _material.shader.name + " -> " + _transparentShader.name);
			_material.shader = _transparentShader; // garde les autres propriétés du matériau (_MainTex, _Color...)
		}
		
		// force le mode transparence (Fade) pour que l'alpha soit pris en compte,
		// quel que soit le matériau d'origine (opaque ou non) ; fallback _BaseColor si URP
		_colorProperty = _material.HasProperty("_Color") ? "_Color" : "_BaseColor";
		_material.SetFloat("_Mode", 3f);
		_material.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
		_material.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
		_material.SetInt("_ZWrite", 0);
		_material.EnableKeyword("_ALPHABLEND_ON");
		_material.renderQueue = 3000; // queue Transparent
		
		_defaultColor = _material.GetColor(_colorProperty);
		if (debugMode > 0) Debug.Log(this + " Awake mat=" + _material.name + " shader=" + _material.shader.name + " colorProp=" + _colorProperty + " layer=" + gameObject.layer);
	}

	private void Start()
	{
		_currentBlend = _targetBlend = 1.0f;
	}

	private void LateUpdate()
	{
		_currentBlend = Mathf.MoveTowards(_currentBlend, _targetBlend, Time.unscaledDeltaTime * tweenSpeed);
		_material.SetColor(_colorProperty, Utils.ColorAlpha(_defaultColor, _currentBlend));
	}
}