using UnityEngine;
using CallbackContext = UnityEngine.InputSystem.InputAction.CallbackContext;

/// <summary>Contexte frame pour le contrôle caméra (étape 4 du refactor GameInput).</summary>
public struct CameraInputContext
{
	public InputSystem_Actions inputSystem;
	public Vector2 mousePosition;
	public CameraPivot cameraPivot;
	public int debugMode;
	public System.Action markMouseMoved; // middle-click drag -> mouseHasMoved = true côté GameInput
}

/// <summary>
/// Contrôle la caméra depuis les entrées joueur : déplacement (Move), orbit (touches Orbit / drag middle-click),
/// pan au bord de l'écran (TryPanWithMouse), zoom molette. Extrait de GameInput.Update (étape 4).
/// </summary>
public class CameraInputController
{
	// réglages (recopiés depuis les [SerializeField] de GameInput dans Awake)
	public float orbitSpeedAngle = 180f;
	public bool orbitCameraFromCenterScreen;
	public bool orbitCameraY;
	public float orbitInertia => CameraSettings.DefaultSettings.orbitInertia;

	/// <summary>Middle-click maintenu (lu par GameInput pour le curseur et le picking).</summary>
	public bool HoldMiddleClick { get; private set; }

	private Vector2 orbitAxis, orbitDelta;
	private Vector2 middleClickMousePosition;
	private bool orbitWithInputs;

	public void Update(in CameraInputContext ctx)
	{
		var input = ctx.inputSystem.Player;
		var pivot = ctx.cameraPivot;

		if (input.Move.IsPressed())
		{
			pivot.MoveFromInput(input.Move.ReadValue<Vector2>() * Time.unscaledDeltaTime);
		}

		if (input.MiddleClick.WasReleasedThisFrame())
		{
			HoldMiddleClick = false;
		}

		if (input.MiddleClick.WasPressedThisFrame())
		{
			HoldMiddleClick = true;
			middleClickMousePosition = ctx.mousePosition;
			if (ctx.debugMode > 0) Debug.Log("CameraInputController middleClickMousePosition=" + middleClickMousePosition);
		}

		orbitAxis = input.Orbit.ReadValue<Vector2>();
		orbitWithInputs = (orbitAxis.magnitude + orbitDelta.magnitude) >= Consts.MinMagnitude;

		if (orbitWithInputs)
		{
			orbitDelta.x = orbitInertia <= 0 ? orbitAxis.x : Mathf.Lerp(orbitDelta.x, orbitAxis.x, Time.unscaledDeltaTime * orbitInertia);
			orbitDelta.y = orbitInertia <= 0 ? orbitAxis.y : Mathf.Lerp(orbitDelta.y, orbitAxis.y, Time.unscaledDeltaTime * orbitInertia);

			if (ctx.debugMode > 1)
				Debug.Log("CameraInputController orbitDelta=" + orbitDelta + " orbitAxis=" + orbitAxis);

			if (!HoldMiddleClick)
			{
				pivot.Orbit(orbitDelta.x, orbitDelta.y, Time.unscaledDeltaTime * orbitSpeedAngle);
			}
		}

		if (HoldMiddleClick)
		{
			if (orbitCameraFromCenterScreen)
			{
				orbitDelta.x = Screen.width / 2f - ctx.mousePosition.x;
			}
			else
			{
				orbitDelta.x = (middleClickMousePosition - ctx.mousePosition).x;
			}

			orbitDelta.y = 0;

			if (orbitCameraY)
			{
				if (Mathf.Abs(orbitDelta.x) > Mathf.Abs(orbitDelta.y))
				{
					orbitDelta.x = 0;

					if (orbitCameraFromCenterScreen)
					{
						orbitDelta.y = Screen.height / 2f - ctx.mousePosition.y;
					}
					else
					{
						orbitDelta.y = (middleClickMousePosition - ctx.mousePosition).y;
					}
				}
			}

			orbitDelta.x /= Screen.width;
			orbitDelta.y /= Screen.height;
			pivot.Orbit(orbitDelta.x, orbitDelta.y);

			ctx.markMouseMoved?.Invoke();
		}
		else
		{
			pivot.TryPanWithMouse(ctx.mousePosition, Time.unscaledDeltaTime);
		}
	}

	/// <summary>Molette : zoom (callback InputSystem UI.ScrollWheel, enregistré par GameInput).</summary>
	public void OnZoom(CallbackContext ctx, bool hasFocus, CameraPivot pivot)
	{
		if (hasFocus) pivot.Zoom(-ctx.ReadValue<Vector2>().y);
	}
}
