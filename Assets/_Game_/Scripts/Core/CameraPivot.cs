using System;
using System.Collections;
using System.ComponentModel;
using System.Linq;
using UnityEngine;
using Component = UnityEngine.Component;
using LightType = UnityEngine.LightType;

public class CameraPivot : MonoBehaviour
{
#if UNITY_EDITOR
    //public Object controllerObj;
    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.cyan;
        Gizmos.DrawSphere(focusPosition, 0.5f);
        //UpdateBounds();
        //UpdateAnimator();
        //UpdateSpotLight();
    }

    private void OnDrawGizmos()
    {
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireCube(worldBounds.center, worldBounds.size);
        if (!Application.isPlaying)
        {
            UpdatePosition();
        }
    }
#endif
    
    [ContextMenu("UpdateSunLight")]
    public void UpdateSunLight()
    {
        //if (!updateSunLightPosition) return;
        if (!sunLight)
            sunLight = FindObjectsByType<Light>(FindObjectsInactive.Exclude, FindObjectsSortMode.None)
                .FirstOrDefault(l => l.type == LightType.Directional && l.CompareTag(Tags.TagPlayer));
        if (sunLight)
        {
            sunLight.transform.rotation = transform.rotation;
        }
    }

    [ContextMenu("ResetFocus")]
    public void ResetFocus()
    {
        focusPosition = worldBounds.center;
        editorYaw = 0;
        editorFocusY = 0f;
        editorFocusX = editorFocusZ = 0.5f;
        UpdatePosition();
        Utils.SetDirty(this);
    }

    [ContextMenu("FocusFirstCharacter")]
    public void FocusFirstCharacter()
    {
        var firstCharacter = Utils.FindObjects<CharacterEntity>()
            .OrderBy(c => (c.CompareTag(Tags.TagPlayer) ? 0 : 1) + c.transform.GetSiblingIndex())
            .FirstOrDefault();
        
        if (firstCharacter)
        {
            enableEditorMovement = false;
            Focus(firstCharacter);
            UpdatePosition();
            return;
        }
        
        Debug.LogWarning("no character found!");
    }
    
    public void ApplySettings(CameraSettings newSettings = null)
    {
        _cameraSettings = newSettings ? newSettings : CameraSettings.DefaultSettings;
        if (!_cameraSettings)
        {
            Debug.LogWarning(this + " no camera settings");
            return;
        }
        
        lerpSpeed = _cameraSettings.lerpSpeed;
        inputSpeed = _cameraSettings.inputSpeed;
        panSpeed = _cameraSettings.panSpeed;
        screenPadding = _cameraSettings.screenPadding;
        zoomSpeed = _cameraSettings.zoomSpeed;
        rotationSpeed = _cameraSettings.rotationSpeed;
        orbitSpeed = _cameraSettings.orbitSpeed;
        orbitMaxSpeed = _cameraSettings.orbitMaxSpeed;
    }
    
    public static CameraPivot Instance => instance;
    public static int debugMode { get; set; }
    
    [ReadOnly] [SerializeField] private Vector3 focusPosition;
    
    [Header("Editor")] 
    [SerializeField] private bool enableEditorMovement;
    [SerializeField] private Transform focusTransform;
    [Space]
    [Range(0f,1f)] [SerializeField] private float editorFocusY = 0f;
    [Range(0f,1f)] [SerializeField] private float editorFocusX = .5f;
    [Range(0f,1f)] [SerializeField] private float editorFocusZ = .5f;
    [Space]
    [Range(-180f, 180)][SerializeField]  private float editorYaw; 
    [Space]
    [Header("Bounds")]
    [ReadOnly] [SerializeField] private Bounds worldBounds;
    [Space]
    [Header("Scene Settings")]
    [Range(0f,1f)] [SerializeField] private  float awakeZoom = 0.2f;
    [Space]
    [Header("References")]
    [SerializeField] private Transform rotationPivot;
    [SerializeField] private Transform positionPivot;
    [SerializeField] private AnimationCurve rotationCurve;
    [SerializeField] private AnimationCurve positionCurve;
    [SerializeField] private bool updateFog;
    [SerializeField] private AnimationCurve fogStartCurve;
    [SerializeField] private AnimationCurve fogEndCurve;
    [Space]
    [Header("ReadOnly (CameraSettings)")]
    [ReadOnly] [SerializeField] private float lerpSpeed = 1.5f;
    [ReadOnly] [SerializeField] private float inputSpeed = 10.0f;
    [ReadOnly] [SerializeField] private float panSpeed = 8.0f;
    [ReadOnly] [SerializeField] private int screenPadding = 2;
    [ReadOnly] [SerializeField] private float zoomSpeed = 1.0f;
    [ReadOnly] [SerializeField] private Vector2 rotationSpeed = new Vector2(3.0f, 6.0f);
    [ReadOnly] [SerializeField] private Vector2 orbitSpeed = new Vector2(3.0f, 6.0f);
    [ReadOnly] [SerializeField] private Vector2 orbitMaxSpeed = new Vector2(-1f, -1f);

    
    #region PUBLIC

    public void SetRotation(int cameraRotation)
    {
        currentYaw = desiredYaw = cameraRotation;
    }

    public int GetRotation()
    {
        return Mathf.RoundToInt(desiredYaw);
    }
    
    public float GetDistanceTo(Vector3 world) => Vector3.Distance(focusPosition, world);
    public Vector3 GetFocusPosition()
    {
        return focusPosition;
    }
    public Bounds GetWorldBounds() => worldBounds;
    public void SetWorldBounds(Bounds bounds, bool updatePosition = true)
    {
        worldBounds = bounds;
        if(updatePosition) UpdatePosition();
    }

    public void StartFollow(Transform target)
    {
        followTransform = target;
    }

    public void Focus(UnityEngine.Object go)
    {
        if(go is Component) Focus(((Component)go).transform.position);
        else if (go is GameObject) Focus(((GameObject)go).transform.position);
        else Debug.LogWarning(this + " invalid object to focus: " + go);
    }
    
    public void Focus(Vector3 world)
    {
        focusPosition = world;
        lastTimeFocused = Time.realtimeSinceStartup;
        followTransform = null;
    }

    public void MoveFromInput(Vector2 readValue)
    {
        var world = new Vector3(readValue.x, 0, readValue.y);
        world = Quaternion.Euler(0, desiredYaw, 0) * world;
        focusPosition.x += world.x * inputSpeed;
        focusPosition.z += world.z * inputSpeed;
        followTransform = null;
    }

    public void Zoom(float delta)
    {
        desiredZoom = Mathf.Clamp01(desiredZoom + zoomSpeed * delta * 0.1f);
    }

    public void SetZoom(float value)
    {
        if (debugMode > 0) Debug.Log(this + " SetZoom " + value);
        desiredZoom = Mathf.Clamp01(value);
    }

    public Coroutine OrbitTowards(float yaw)
    {
        StopAllCoroutines();
        return StartCoroutine(DoOrbitTowards(yaw));
    }

    private bool orbitCoroutine;
    private IEnumerator DoOrbitTowards(float yaw)
    {
        orbitCoroutine = true;
        while (orbitCoroutine)
        {
            desiredYaw = Mathf.MoveTowardsAngle(desiredYaw, yaw, Time.deltaTime * Mathf.Max(orbitMaxSpeed.x, orbitSpeed.x) * Consts.RAD_TO_DEG);
            yield return null;
        }
    }

    public void Orbit(float deltaX, float deltaY, float inputScale = 0f)
    {
        orbitCoroutine = false;
        if (debugMode > 0) Debug.Log(this + " Orbit " + deltaX + " " + deltaY + " " + inputScale);
        orbitScale = new Vector2(deltaX, deltaX);
        if (inputScale != 0f)
        {
            orbitScale *= inputScale;
        }
        else
        {
            orbitScale *= orbitSpeed;
            if (orbitMaxSpeed.x > 0) orbitScale.x = Mathf.Clamp(orbitScale.x, -orbitMaxSpeed.x, orbitMaxSpeed.x);
            if (orbitMaxSpeed.y > 0) orbitScale.y = Mathf.Clamp(orbitScale.y, -orbitMaxSpeed.y, orbitMaxSpeed.y);
        }

        if (orbitScale.x != 0f)
        {
            desiredYaw += orbitScale.x;
            desiredYaw %= 360.0f;
            if (debugMode > 0) Debug.Log(this + " OrbitX " + orbitScale.x + " " + desiredYaw);
        }
        
        if (orbitScale.y != 0f)
        {
            Zoom( orbitSpeed.y);
            if (debugMode > 0) Debug.Log(this + " OrbitY " + orbitScale.y + " " + currentZoom);
        }
    }
    
    public bool TryPanWithMouse(Vector2 mousePosition, float scale)
    {
        if (Time.realtimeSinceStartup - lastTimeFocused < CameraSettings.DefaultSettings.cameraFocusLockTime) return false;
        if (mousePosition.x < 0 || mousePosition.y < 0) return false;
        var screen = new Vector2(Screen.width, Screen.height);
        if (mousePosition.x > screen.x || mousePosition.y > screen.y) return false;
        var motion = new Vector3();
        if (mousePosition.x - screenPadding <= 0f) motion.x = -1f;
        if (mousePosition.x + screenPadding >= screen.x) motion.x = 1f;
        if (mousePosition.y - screenPadding <= 0f) motion.z = -1f;
        if (mousePosition.y + screenPadding >= screen.y) motion.z = 1f;
        if (motion.sqrMagnitude > 0f)
        {
            //Debug.Log(this + " " + mousePosition + " " + screen + " " + motion);
            focusPosition += Quaternion.Euler(0, desiredYaw, 0) * motion * panSpeed * scale;
            followTransform = null;
            return true;
        }

        return false;
    }
    
    #endregion
    
    #region PRIVATE
    
    
    private static CameraPivot instance;
    
    private Light sunLight;
    private float desiredYaw;
    private float currentYaw;
    private float currentZoom;
    private float desiredZoom;
    private float lastTimeFocused;
    private Quaternion desiredRotation;
    private Vector3 currentPosition;
    private Vector2 orbitScale;
    private CameraSettings _cameraSettings;
    private Transform followTransform;

    private void Awake()
    {
        if (instance) Debug.LogError(this + " duplicated!");
        instance = this;
        desiredZoom = currentZoom = awakeZoom;
    }

    private void Start()
    {
        ApplySettings();
    }

    private void LateUpdate()
    {
        UpdatePosition();
        UpdateFog();
    }
    
    private void FixedUpdate()
    {
        rotationPivot.localEulerAngles = new Vector3(-rotationCurve.Evaluate(currentZoom), 0, 0);
        positionPivot.localPosition = Vector3.up * positionCurve.Evaluate(currentZoom);
    }
    
    /*private void UpdateBounds()
    {
        if (worldHeight <= 0f) return;
        worldBounds.center = Vector3.up * worldHeight + Vector3.up * worldY;
        worldBounds.extents = new Vector3(worldBounds.extents.x, worldHeight, worldBounds.extents.z);
    }*/

    private void UpdateFog()
    {
        if (!updateFog) return;
        RenderSettings.fogStartDistance = fogStartCurve.Evaluate(currentZoom);
        RenderSettings.fogEndDistance = fogEndCurve.Evaluate(currentZoom);
    }
    
    private void UpdatePosition()
    {
        currentZoom = Mathf.Lerp(currentZoom, desiredZoom, Time.unscaledDeltaTime * Mathf.PI);
        
#if UNITY_EDITOR
        if (!Application.isPlaying)
        {
            if (!focusTransform)
            {
                focusTransform = Utils.FindFirstObject<PlayerStart>()?.transform;
            }
            
            if (focusTransform)
            {
                Focus(focusTransform);
                focusTransform = null;
            }
            
            if (enableEditorMovement)
            {
                focusPosition.y = Mathf.Lerp(worldBounds.center.y - worldBounds.extents.y, worldBounds.center.y + worldBounds.extents.y, editorFocusY);
                focusPosition.x = Mathf.Lerp(worldBounds.center.x - worldBounds.extents.x, worldBounds.center.x + worldBounds.extents.x, editorFocusX);
                focusPosition.z = Mathf.Lerp(worldBounds.center.z - worldBounds.extents.z, worldBounds.center.z + worldBounds.extents.z, editorFocusZ);
            }
        }
        else
        {
            focusTransform = null;
        }
#endif

        if (followTransform)
        {
            focusPosition = followTransform.position;
        }
        
        focusPosition = worldBounds.ClosestPoint(focusPosition);

        focusPosition.y = worldBounds.center.y;
        
        // lerp rotation
        currentYaw = !Application.isPlaying ? enableEditorMovement ? editorYaw : desiredYaw : Mathf.LerpAngle(currentYaw, desiredYaw, Time.unscaledDeltaTime * rotationSpeed.y * Consts.RAD_TO_DEG);
        
        // lerp
        currentPosition = Vector3.Lerp(currentPosition, focusPosition,
            Application.isPlaying ? Time.unscaledDeltaTime * lerpSpeed : 1);
        
        // set
        transform.position = currentPosition;
        transform.rotation = Quaternion.Euler(
            transform.eulerAngles.x,
            currentYaw,
            transform.eulerAngles.z
        );
    }
    
    #endregion
}
