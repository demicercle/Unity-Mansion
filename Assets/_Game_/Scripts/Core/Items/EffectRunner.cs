using System.Collections;
using UnityEngine;

/// <summary>
/// Singleton MonoBehaviour qui exécute les coroutines des ItemEffect
/// (un ScriptableObject ne peut pas lancer de coroutine lui-même).
/// Créé à la volée, en DontDestroyOnLoad.
/// </summary>
public class EffectRunner : MonoBehaviour
{
	private static EffectRunner _instance;

	public static EffectRunner Instance
	{
		get
		{
			if (!_instance)
			{
				var go = new GameObject(nameof(EffectRunner));
				DontDestroyOnLoad(go);
				_instance = go.AddComponent<EffectRunner>();
			}
			return _instance;
		}
	}

	/// <summary>Lance une coroutine d'effet (fusée, dégâts sur la durée, ...).</summary>
	public static Coroutine Run(IEnumerator routine) => Instance.StartCoroutine(routine);

	private void Awake() => _instance = this;

	private void OnDestroy()
	{
		if (_instance == this) _instance = null;
	}
}
