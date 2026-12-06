using System;
using System.Collections.Generic;
using UnityEngine;


public class CameraTrigger : MonoBehaviour
{
	public static int debugMode { get; set; }

	[SerializeField] private float raycastDistance;
	[SerializeField] private float raycastRadius;
	[SerializeField] private LayerMask raycastMask;

	private List<RoofRenderer> _roofs = new List<RoofRenderer>();
	
	private void FixedUpdate()
	{
		foreach (var roof in _roofs)
			roof.SetBlend(true);

		_roofs.Clear();

		if (raycastRadius * raycastDistance > 0f)
		{
			var hits = Physics.SphereCastAll(new Ray(transform.position, transform.forward), raycastRadius, raycastDistance, raycastMask);
			if (debugMode > 0) Debug.Log(this + " SphereCast pos=" + transform.position + " dir=" + transform.forward + " mask=" + raycastMask.value + " hits=" + hits.Length);
			foreach (var hit in hits)
			{
				if (hit.collider.TryGetComponent(out RoofRenderer roof) && !_roofs.Contains(roof))
				{
					_roofs.Add(roof);
					roof.SetBlend(false);
					if (debugMode > 0) Debug.Log(this + " hide roof " + roof);
				}
				else if (debugMode > 1)
				{
					Debug.Log(this + " hit " + hit.collider.name + " layer=" + hit.collider.gameObject.layer + " sans RoofRenderer");
				}
			}
		}
	}

	private void OnDrawGizmosSelected()
	{
		Gizmos.color = Color.yellow;
		Gizmos.DrawLine(transform.position, transform.position + transform.forward * raycastDistance);
		Utils.DrawGizmosCircle(transform.position, transform.forward, raycastRadius);
		Utils.DrawGizmosCircle(transform.position + transform.forward * raycastDistance, transform.forward, raycastRadius);

		foreach (var roof in _roofs)
		{
			if (roof.TryGetComponent(out Renderer rd))
			{
				Gizmos.color = Color.softYellow;
				Gizmos.DrawWireCube(rd.bounds.center, rd.bounds.size);
			}
		}
	}
}