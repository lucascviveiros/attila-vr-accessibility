using UnityEngine;

[RequireComponent(typeof(Camera))]
public class WalkAndLookAt : Singleton<WalkAndLookAt>
{
    [Header("Alvo (a câmera SEMPRE olha para ele)")]
    [SerializeField] private Transform lookAtTarget;

    [Header("Movimento (WASD)")]
    [SerializeField] private float moveSpeed = 6f;
    [SerializeField] private float runMultiplier = 1.7f;
    [SerializeField] private bool lockToGroundPlane = true; // ignora Y no WASD (anda no plano)
    [SerializeField] private float verticalSpeed = 4f;      // Space/Ctrl

    [Header("Órbita/Rotação (Setas e Botões)")]
    [SerializeField] private float orbitYawSpeed = 120f;    
    [SerializeField] private float orbitPitchSpeed = 90f;   
    [SerializeField] private float buttonStepDegrees = 15f; // por clique de botão UI
    [SerializeField] private float minPitch = -80f;
    [SerializeField] private float maxPitch = 80f;
    [SerializeField] private bool invertPitchButtons = false;

    [Header("Zoom (opcional – scroll)")]
    [SerializeField] private float zoomSpeed = 5f;
    [SerializeField] private float minDistance = 1.5f;
    [SerializeField] private float maxDistance = 100f;


    // NOVOS:
    [SerializeField] private bool zoomByFov = false; // se true, usa FOV da câmera
    [SerializeField] private float fovZoomSpeed = 200f;
    [SerializeField] private float minFov = 20f;
    [SerializeField] private float maxFov = 90f;
    [SerializeField] private float zoomSmoothTime = 0.12f;

    private float targetDistance;     // p/ suavizar zoom por distância
    private float distanceVel;        // vel. do SmoothDamp
    private Camera cam;               // cache


    // estado esférico relativo ao alvo
    private float yaw;     // graus
    private float pitch;   // graus
    private float distance;
    
    private void Start()
    {
        if (lookAtTarget != null) RecomputeSphericalFromCurrent();
        else distance = 10f; // fallback

        targetDistance = distance; // NOVO
        cam = GetComponent<Camera>(); // NOVO

        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }
    
    private void HandleScrollZoom()
    {
        if (lookAtTarget == null) return;

        float scroll = Input.GetAxis("Mouse ScrollWheel");

        if (zoomByFov)
        {
            if (Mathf.Abs(scroll) > 0.0001f)
            {
                // scroll positivo (roda pra frente) => +FOV => zoom-out
                float deltaFov = -scroll * fovZoomSpeed * Time.deltaTime;
                cam.fieldOfView = Mathf.Clamp(cam.fieldOfView + deltaFov, minFov, maxFov);
            }
            // FOV não mexe na posição, então apenas mantemos o lookAt no Update()
            return;
        }

        // ---- Zoom por distância (ó rbita), sempre "zoom-out" ao rolar ----
        if (Mathf.Abs(scroll) > 0.0001f)
        {
            // qualquer rolagem => afastar (zoom-out)
            //float factor2 = 1f + zoomSpeed * Time.deltaTime * 10f;
            //targetDistance = Mathf.Clamp(targetDistance * factor2, minDistance, maxDistance);

            float factor = 1f - (scroll * zoomSpeed * Time.deltaTime * 10f);
            targetDistance = Mathf.Clamp(targetDistance * factor, minDistance, maxDistance);

        }

        // suavização até a nova distância
        float oldDistance = distance;
        distance = Mathf.SmoothDamp(distance, targetDistance, ref distanceVel, zoomSmoothTime);

        if (!Mathf.Approximately(distance, oldDistance))
            ApplySpherical();
    }



    private void Update()
    {
        HandleMove();
        HandleKeyboardOrbit();
        HandleScrollZoom();

        if (lookAtTarget != null)
        {
            RecomputeSphericalFromCurrent(); // após WASD
            transform.LookAt(lookAtTarget.position, Vector3.up);
        }
    }

    private void HandleMove()
    {
        float dt = Time.deltaTime;
        float h = Input.GetAxisRaw("Horizontal"); // A/D
        float v = Input.GetAxisRaw("Vertical");   // W/S
        float y = 0f;
        if (Input.GetKey(KeyCode.Space)) y += 1f; // subir
        if (Input.GetKey(KeyCode.LeftControl)) y -= 1f; // descer

        Vector3 fwd = transform.forward;
        Vector3 right = transform.right;
        if (lockToGroundPlane) { fwd.y = 0; right.y = 0; fwd.Normalize(); right.Normalize(); }

        Vector3 moveDir = fwd * v + right * h;
        if (!lockToGroundPlane)
            moveDir += Vector3.up * y * (verticalSpeed / Mathf.Max(moveSpeed, 0.0001f));

        bool running = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
        float speed = moveSpeed * (running ? runMultiplier : 1f);

        Vector3 delta = moveDir.normalized * speed * dt;
        if (lockToGroundPlane && Mathf.Abs(y) > 0.01f)
            delta += Vector3.up * (y * verticalSpeed * dt);

        transform.position += delta;
    }

    private void HandleKeyboardOrbit()
    {
        if (lookAtTarget == null) return;
        float dt = Time.deltaTime;

        float yawInput = 0f;
        if (Input.GetKey(KeyCode.LeftArrow)) yawInput -= 1f;
        if (Input.GetKey(KeyCode.RightArrow)) yawInput += 1f;

        float pitchInput = 0f;
        if (Input.GetKey(KeyCode.UpArrow)) pitchInput += 1f;
        if (Input.GetKey(KeyCode.DownArrow)) pitchInput -= 1f;

        if (invertPitchButtons) pitchInput *= -1f;

        if (yawInput == 0f && pitchInput == 0f) return;

        yaw += yawInput * orbitYawSpeed * dt;
        pitch += pitchInput * orbitPitchSpeed * dt;
        pitch = Mathf.Clamp(pitch, minPitch, maxPitch);

        ApplySpherical();
    }

  /*  private void HandleScrollZoom()
    {
        if (lookAtTarget == null) return;
        float scroll = Input.GetAxis("Mouse ScrollWheel");
        if (Mathf.Abs(scroll) > 0.0001f)
        {
            distance *= 1f - scroll * zoomSpeed * Time.deltaTime * 10f;
            distance = Mathf.Clamp(distance, minDistance, maxDistance);
            ApplySpherical();
        }
    }*/

    // -------- Métodos públicos para ligar nos seus UI Buttons --------
    public void RotateLeftButton()
    {
        if (lookAtTarget == null) return;
        yaw -= buttonStepDegrees;
        ApplySpherical();
    }

    public void RotateRightButton()
    {
        if (lookAtTarget == null) return;
        yaw += buttonStepDegrees;
        ApplySpherical();
    }

    public void PitchUpButton()
    {
        if (lookAtTarget == null) return;
        pitch += (invertPitchButtons ? -1f : 1f) * buttonStepDegrees;
        pitch = Mathf.Clamp(pitch, minPitch, maxPitch);
        ApplySpherical();
    }

    public void PitchDownButton()
    {
        if (lookAtTarget == null) return;
        pitch -= (invertPitchButtons ? -1f : 1f) * buttonStepDegrees;
        pitch = Mathf.Clamp(pitch, minPitch, maxPitch);
        ApplySpherical();
    }

    public void SetTarget(Transform newTarget)
    {
        lookAtTarget = newTarget;
        if (lookAtTarget != null) RecomputeSphericalFromCurrent();
    }

    // ---------------- Utilitários ----------------
   /* private void RecomputeSphericalFromCurrent()
    {
        if (lookAtTarget == null) return;

        Vector3 offset = transform.position - lookAtTarget.position;
        distance = offset.magnitude;
        if (distance < 0.0001f) distance = 0.0001f;

        yaw = Mathf.Atan2(offset.x, offset.z) * Mathf.Rad2Deg;
        float r = offset.magnitude;
        pitch = Mathf.Asin(offset.y / r) * Mathf.Rad2Deg;
        pitch = Mathf.Clamp(pitch, minPitch, maxPitch);
    }*/

    private void RecomputeSphericalFromCurrent()
    {
        if (lookAtTarget == null) return;

        Vector3 offset = transform.position - lookAtTarget.position;
        distance = offset.magnitude;
        if (distance < 0.0001f) distance = 0.0001f;

        yaw = Mathf.Atan2(offset.x, offset.z) * Mathf.Rad2Deg;
        float r = offset.magnitude;
        pitch = Mathf.Asin(offset.y / r) * Mathf.Rad2Deg;
        pitch = Mathf.Clamp(pitch, minPitch, maxPitch);

        // Novo: mantém coerência entre distance e targetDistance
        targetDistance = distance;
    }


    private void ApplySpherical()
    {
        if (lookAtTarget == null) return;

        float yawRad = yaw * Mathf.Deg2Rad;
        float pitchRad = pitch * Mathf.Deg2Rad;

        float x = distance * Mathf.Cos(pitchRad) * Mathf.Sin(yawRad);
        float y = distance * Mathf.Sin(pitchRad);
        float z = distance * Mathf.Cos(pitchRad) * Mathf.Cos(yawRad);

        transform.position = lookAtTarget.position + new Vector3(x, y, z);
        transform.LookAt(lookAtTarget.position, Vector3.up);
    }

    public void CalibrateSpeeds(float referenceSize)
    {
        // referência "normal" = 10m
        float scale = referenceSize / 10f;

        moveSpeed = Mathf.Clamp(6f * scale, 1f, 100f);
        verticalSpeed = Mathf.Clamp(4f * scale, 1f, 80f);

        orbitYawSpeed = Mathf.Clamp(120f * scale, 30f, 360f);
        orbitPitchSpeed = Mathf.Clamp(90f * scale, 30f, 270f);

        zoomSpeed = Mathf.Clamp(5f * scale, 1f, 50f);

        Debug.Log($"[WalkAndLookAt] Recalibrado com ref={referenceSize:F2} → move={moveSpeed:F1}, orbitYaw={orbitYawSpeed:F1}, zoom={zoomSpeed:F1}");
    }

}
