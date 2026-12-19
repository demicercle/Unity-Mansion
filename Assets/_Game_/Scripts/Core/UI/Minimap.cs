using UnityEngine;
using UnityEngine.UI;

public class Minimap : MonoBehaviour
{
	[Header("Panel")]
	[SerializeField] private Vector2 panelSize = new Vector2(256f, 192f);
	[SerializeField] private Vector2 panelMargin = new Vector2(16f, 16f);
	[SerializeField] private float panelPadding = 4f;
	[SerializeField] private Color panelBackgroundColor = new Color(0.027f, 0.043f, 0.063f, 0.9f);

	[Header("Camera")]
	[SerializeField] private Vector3 cameraEulerAngles = new Vector3(90f, 0f, -90f);
	[SerializeField] [Min(1f)] private float framingPadding = 1.05f;
	[SerializeField] private LayerMask cullingMask;
	[SerializeField] private Color cameraBackgroundColor = new Color(0.027f, 0.043f, 0.063f, 1f);

	[Header("Focus Marker")]
	[SerializeField] [Min(1f)] private float focusMarkerSize = 12f;
	[SerializeField] private Color focusMarkerColor = new Color(1f, 0.8f, 0.1f, 1f);

	[Header("Render Texture")]
	[SerializeField] [Min(16)] private int textureWidth = 512;

	private LevelComponent currentLevel;
	private GameObject panel;
	private RawImage minimapImage;
	private RectTransform focusMarker;
	private Camera minimapCamera;
	private RenderTexture renderTexture;

	private void Awake()
	{
		if (cullingMask.value == 0)
		{
			cullingMask = LayerMask.GetMask("Default", "TransparentFX", "Ignore Raycast", "Water", "Ground", "Wall", "Trigger", "Prop", "Fog");
		}
		CreatePanel();
		CreateCamera();
		CreateRenderTexture();
	}

	private void OnEnable()
	{
		GameTurnManager.Instance.onSceneLoaded += RefreshLevel;
		RefreshLevel();
	}

	private void OnDisable()
	{
		if (GameTurnManager.Instance) GameTurnManager.Instance.onSceneLoaded -= RefreshLevel;
		if (minimapCamera) minimapCamera.enabled = false;
	}

	private void OnDestroy()
	{
		if (GameTurnManager.Instance) GameTurnManager.Instance.onSceneLoaded -= RefreshLevel;
		if (minimapCamera) Destroy(minimapCamera.gameObject);
		if (panel) Destroy(panel);
		if (renderTexture)
		{
			renderTexture.Release();
			Destroy(renderTexture);
		}
	}

	private void LateUpdate()
	{
		var cameraPivot = CameraPivot.Instance;
		if (!focusMarker || !minimapCamera || !minimapCamera.enabled || !cameraPivot)
		{
			if (focusMarker) focusMarker.gameObject.SetActive(false);
			return;
		}

		var viewport = minimapCamera.WorldToViewportPoint(cameraPivot.GetFocusPosition());
		bool visible = viewport.z > 0f
			&& viewport.x >= 0f && viewport.x <= 1f
			&& viewport.y >= 0f && viewport.y <= 1f;
		focusMarker.gameObject.SetActive(visible);
		if (!visible) return;

		var anchor = new Vector2(viewport.x, viewport.y);
		focusMarker.anchorMin = anchor;
		focusMarker.anchorMax = anchor;
		focusMarker.anchoredPosition = Vector2.zero;
	}

	private void RefreshLevel() => SetLevel(Utils.FindFirstObject<LevelComponent>());

	private void SetLevel(LevelComponent level)
	{
		currentLevel = level;
		var cameraPivot = CameraPivot.Instance;
		var bounds = cameraPivot ? cameraPivot.GetWorldBounds() : default;
		bool hasLevel = currentLevel && cameraPivot && bounds.size.sqrMagnitude > 0.01f;
		panel.SetActive(hasLevel);
		minimapCamera.enabled = hasLevel && isActiveAndEnabled;
		if (!hasLevel) return;

		FrameCamera(bounds);
	}

	private void FrameCamera(Bounds bounds)
	{
		var rotation = Quaternion.Euler(cameraEulerAngles);
		var inverseRotation = Quaternion.Inverse(rotation);
		float minX = float.MaxValue;
		float maxX = float.MinValue;
		float minY = float.MaxValue;
		float maxY = float.MinValue;
		float minZ = float.MaxValue;
		float maxZ = float.MinValue;

		for (int x = -1; x <= 1; x += 2)
		{
			for (int y = -1; y <= 1; y += 2)
			{
				for (int z = -1; z <= 1; z += 2)
				{
					var corner = bounds.center + Vector3.Scale(bounds.extents, new Vector3(x, y, z));
					var local = inverseRotation * (corner - bounds.center);
					minX = Mathf.Min(minX, local.x);
					maxX = Mathf.Max(maxX, local.x);
					minY = Mathf.Min(minY, local.y);
					maxY = Mathf.Max(maxY, local.y);
					minZ = Mathf.Min(minZ, local.z);
					maxZ = Mathf.Max(maxZ, local.z);
				}
			}
		}

		float halfWidth = Mathf.Max(Mathf.Abs(minX), Mathf.Abs(maxX));
		float halfHeight = Mathf.Max(Mathf.Abs(minY), Mathf.Abs(maxY));
		float halfDepth = Mathf.Max(Mathf.Abs(minZ), Mathf.Abs(maxZ));
		float aspect = (float)renderTexture.width / renderTexture.height;
		float distance = bounds.extents.magnitude + 100f;

		minimapCamera.transform.rotation = rotation;
		minimapCamera.transform.position = bounds.center - rotation * Vector3.forward * distance;
		minimapCamera.orthographicSize = Mathf.Max(halfHeight, halfWidth / aspect) * Mathf.Max(1f, framingPadding);
		minimapCamera.nearClipPlane = 0.1f;
		minimapCamera.farClipPlane = distance + halfDepth + 100f;
	}

	private void CreatePanel()
	{
		panel = new GameObject("MinimapPanel", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
		panel.layer = LayerMask.NameToLayer("UI");
		var panelRect = panel.GetComponent<RectTransform>();
		panelRect.SetParent(transform, false);
		panelRect.anchorMin = new Vector2(1f, 1f);
		panelRect.anchorMax = new Vector2(1f, 1f);
		panelRect.pivot = new Vector2(1f, 1f);
		panelRect.anchoredPosition = new Vector2(-panelMargin.x, -panelMargin.y);
		panelRect.sizeDelta = panelSize;
		var background = panel.GetComponent<Image>();
		background.color = panelBackgroundColor;
		background.raycastTarget = false;

		var imageObject = new GameObject("MinimapImage", typeof(RectTransform), typeof(CanvasRenderer), typeof(RawImage));
		imageObject.layer = panel.layer;
		var imageRect = imageObject.GetComponent<RectTransform>();
		imageRect.SetParent(panelRect, false);
		imageRect.anchorMin = Vector2.zero;
		imageRect.anchorMax = Vector2.one;
		imageRect.offsetMin = Vector2.one * panelPadding;
		imageRect.offsetMax = -Vector2.one * panelPadding;
		minimapImage = imageObject.GetComponent<RawImage>();
		minimapImage.raycastTarget = false;
		CreateFocusMarker(imageRect);
	}

	private void CreateFocusMarker(RectTransform parent)
	{
		var markerObject = new GameObject("CameraFocusMarker", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
		markerObject.layer = panel.layer;
		focusMarker = markerObject.GetComponent<RectTransform>();
		focusMarker.SetParent(parent, false);
		focusMarker.anchorMin = new Vector2(0.5f, 0.5f);
		focusMarker.anchorMax = new Vector2(0.5f, 0.5f);
		focusMarker.pivot = new Vector2(0.5f, 0.5f);
		focusMarker.anchoredPosition = Vector2.zero;
		focusMarker.sizeDelta = Vector2.one * focusMarkerSize;
		focusMarker.localRotation = Quaternion.Euler(0f, 0f, 45f);
		var markerImage = markerObject.GetComponent<Image>();
		markerImage.color = focusMarkerColor;
		markerImage.raycastTarget = false;
		markerObject.SetActive(false);
	}

	private void CreateCamera()
	{
		var cameraObject = new GameObject("MinimapCamera");
		minimapCamera = cameraObject.AddComponent<Camera>();
		minimapCamera.enabled = false;
		minimapCamera.orthographic = true;
		minimapCamera.clearFlags = CameraClearFlags.SolidColor;
		minimapCamera.backgroundColor = cameraBackgroundColor;
		minimapCamera.cullingMask = cullingMask;
		minimapCamera.depth = -100f;
		minimapCamera.useOcclusionCulling = false;
		minimapCamera.allowHDR = false;
		minimapCamera.allowMSAA = false;
	}

	private void CreateRenderTexture()
	{
		float width = Mathf.Max(1f, panelSize.x - panelPadding * 2f);
		float height = Mathf.Max(1f, panelSize.y - panelPadding * 2f);
		int textureSize = Mathf.Max(16, textureWidth);
		int textureHeight = Mathf.Max(1, Mathf.RoundToInt(textureSize * height / width));
		renderTexture = new RenderTexture(textureSize, textureHeight, 24, RenderTextureFormat.ARGB32)
		{
			name = "MinimapRenderTexture",
			filterMode = FilterMode.Bilinear,
			wrapMode = TextureWrapMode.Clamp,
			autoGenerateMips = false,
			useMipMap = false
		};
		renderTexture.Create();
		minimapCamera.targetTexture = renderTexture;
		minimapImage.texture = renderTexture;
	}
}
