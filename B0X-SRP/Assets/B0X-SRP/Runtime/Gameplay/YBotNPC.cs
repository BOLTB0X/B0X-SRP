using UnityEngine;

/// <summary>NPC가 사용할 기본 동작 타입</summary>
public enum YBotNPCType
{
    Idle,
    Walk,
    Run
}

/// <summary>NPC 타입에 맞는 Animator 상태를 재생한다. 이동과 충돌은 YBotNPCMovement가 담당한다.</summary>
public class YBotNPC : MonoBehaviour
{
    [SerializeField] private Animator animator;
    private YBotCombat combat;
    [SerializeField] private YBotNPCType npcType = YBotNPCType.Idle;

    [Header("Animator State Paths")]
    [SerializeField] private bool idleDanceEnabled;
    [SerializeField] private string defaultIdleState = "idle";
    [SerializeField] private string[] idleDanceStates =
    {
        "Gangnam Style",
        "Hip Hop Dancing",
        "Flair"
    };
    [SerializeField] private string walkState = "Walking";
    [SerializeField] private string runState = "Running";

    private string selectedIdleDanceState;
    private bool wasReacting;

    public YBotNPCType Type => npcType;

    public void SetIdleDanceEnabled(bool enabled)
    {
        if (idleDanceEnabled == enabled)
            return;

        idleDanceEnabled = enabled;
        selectedIdleDanceState = null;
        SelectIdleDanceIfNeeded();
        PlayTypeAnimation();
    }

    public void ApplyInspectorSettings()
    {
        selectedIdleDanceState = null;
        SelectIdleDanceIfNeeded();
        PlayTypeAnimation();
    }

    private void Awake()
    {
        if (animator == null)
            animator = GetComponentInChildren<Animator>();

        combat = GetComponent<YBotCombat>();
        if (combat == null)
            combat = gameObject.AddComponent<YBotCombat>();

        combat.Initialize(animator);
        SelectIdleDanceIfNeeded();

        PlayTypeAnimation();
    }

    private void Update()
    {
        if (combat == null)
            return;

        bool isReacting = combat.IsReacting;
        if (wasReacting && !isReacting)
            PlayTypeAnimation();

        wasReacting = isReacting;
    }

    /// <summary>스포너가 생성 후 타입을 바꿀 때 사용.</summary>
    public void SetType(YBotNPCType type)
    {
        if (npcType != type)
            selectedIdleDanceState = null;

        npcType = type;
        SelectIdleDanceIfNeeded();
        PlayTypeAnimation();
    }

    private void SelectIdleDanceIfNeeded()
    {
        if (idleDanceEnabled && npcType == YBotNPCType.Idle && string.IsNullOrEmpty(selectedIdleDanceState) &&
            idleDanceStates != null && idleDanceStates.Length > 0)
            selectedIdleDanceState = idleDanceStates[Random.Range(0, idleDanceStates.Length)];
    }

    private void PlayTypeAnimation()
    {
        if (animator == null)
        {
            Debug.LogError("YBotNPC: 자식 오브젝트에서 Animator를 찾지 못함.", this);
            return;
        }

        if (animator.runtimeAnimatorController == null)
        {
            Debug.LogError("YBotNPC: Animator Controller가 할당되지 않음", animator);
            return;
        }

        if (npcType == YBotNPCType.Idle)
        {
            if (!idleDanceEnabled)
            {
                // Existing prefabs may still serialize the old "Idle" value.
                // This controller's actual state is named lowercase "idle".
                if (!TryPlayState(defaultIdleState) && !TryPlayState("idle"))
                    Debug.LogError("YBotNPC: 기본 idle 상태를 찾지 못했습니다. Animator의 실제 상태 이름을 확인하세요.", animator);
                return;
            }

            if (string.IsNullOrEmpty(selectedIdleDanceState))
            {
                Debug.LogError("YBotNPC: 재생할 Idle 없은", this);
                return;
            }

            PlayState(selectedIdleDanceState);
            return;
        }

        PlayState(npcType == YBotNPCType.Walk ? walkState : runState);
    }

    private bool PlayState(string statePath)
    {
        if (!TryPlayState(statePath))
        {
            Debug.LogError($"YBotNPC: Animator 상태 '{statePath}'를 찾지 못함", animator);
            return false;
        }

        return true;
    }

    private bool TryPlayState(string statePath)
    {
        if (string.IsNullOrWhiteSpace(statePath))
            return false;

        int stateHash = Animator.StringToHash(statePath);
        if (!animator.HasState(0, stateHash))
            return false;

        animator.Play(stateHash, 0, 0f);
        return true;
    }
}
