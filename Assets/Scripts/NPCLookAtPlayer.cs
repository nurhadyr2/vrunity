using UnityEngine;

[RequireComponent(typeof(Animator))]
public class NPCLookAtPlayer : MonoBehaviour
{
    [Header("Target")]
    [Tooltip("Kosongkan untuk otomatis memakai Camera.main saat Start.")]
    public Transform target;

    [Header("IK Look-At (kepala & badan ikut menoleh)")]
    [Range(0f, 1f)] public float lookWeight = 1f;     
    [Range(0f, 1f)] public float bodyWeight = 0.3f;   
    [Range(0f, 1f)] public float headWeight = 0.8f;   
    [Range(0f, 1f)] public float eyesWeight = 0.5f;   
    [Range(0f, 1f)] public float clampWeight = 0.5f;  
    [Tooltip("Halus-kan transisi look-at saat target muncul/hilang.")]
    public float weightSmoothing = 4f;

    [Header("Body Yaw (putar badan menghadap player, sumbu Y saja)")]
    public bool rotateBodyToFacePlayer = true;
    [Tooltip("Hanya berputar jika player keluar dari sudut ini (derajat).")]
    public float faceThresholdAngle = 45f;
    public float bodyTurnSpeed = 2f;

    [Header("Batas Jarak")]
    [Tooltip("Hentikan menatap jika player lebih jauh dari ini. 0 = tanpa batas.")]
    public float maxDistance = 0f;

    private Animator animator;
    private float currentLookWeight;

    void Start()
    {
        animator = GetComponent<Animator>();

        if (target == null && Camera.main != null)
            target = Camera.main.transform;
    }

    bool TargetInRange()
    {
        if (target == null) return false;
        if (maxDistance <= 0f) return true;
        return (target.position - transform.position).sqrMagnitude
               <= maxDistance * maxDistance;
    }

    void OnAnimatorIK(int layerIndex)
    {
        if (animator == null) return;

        float desired = TargetInRange() ? lookWeight : 0f;
        currentLookWeight = Mathf.MoveTowards(
            currentLookWeight, desired, Time.deltaTime * weightSmoothing);

        if (currentLookWeight > 0.001f && target != null)
        {
            animator.SetLookAtPosition(target.position);
            animator.SetLookAtWeight(
                currentLookWeight, bodyWeight, headWeight, eyesWeight, clampWeight);
        }
        else
        {
            animator.SetLookAtWeight(0f);
        }
    }

    void Update()
    {
        if (!rotateBodyToFacePlayer || target == null || !TargetInRange())
            return;

        Vector3 dir = target.position - transform.position;
        dir.y = 0f; 
        if (dir.sqrMagnitude < 0.0001f) return;

        float angle = Vector3.Angle(transform.forward, dir);
        if (angle > faceThresholdAngle)
        {
            Quaternion targetRot = Quaternion.LookRotation(dir);
            transform.rotation = Quaternion.Slerp(
                transform.rotation, targetRot, Time.deltaTime * bodyTurnSpeed);
        }
    }
}
