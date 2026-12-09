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
    [SerializeField] private YBotNPCType npcType = YBotNPCType.Idle;

    [Header("Animator State Paths")]
    [SerializeField] private string[] idleDanceStates =
    {
        "Gangnam Style",
        "Hip Hop Dancing",
        "Flair"
    };
    [SerializeField] private string walkState = "Walking";
    [SerializeField] private string runState = "Running";

    public YBotNPCType Type => npcType;

    private void Awake()
    {
        if (animator == null)
            animator = GetComponentInChildren<Animator>();

        PlayTypeAnimation();
    }

    /// <summary>스포너가 생성 후 타입을 바꿀 때 사용한다.</summary>
    public void SetType(YBotNPCType type)
    {
        npcType = type;
        PlayTypeAnimation();
    }

    private void PlayTypeAnimation()
    {
        if (animator == null)
        {
            Debug.LogError("YBotNPC: 자식 오브젝트에서 Animator를 찾지 못했습니다.", this);
            return;
        }

        if (animator.runtimeAnimatorController == null)
        {
            Debug.LogError("YBotNPC: Animator Controller가 할당되지 않았습니다.", animator);
            return;
        }

        if (npcType == YBotNPCType.Idle)
        {
            if (idleDanceStates == null || idleDanceStates.Length == 0)
            {
                Debug.LogError("YBotNPC: 재생할 Idle 춤 상태가 없습니다.", this);
                return;
            }

            PlayState(idleDanceStates[Random.Range(0, idleDanceStates.Length)]);
            return;
        }

        PlayState(npcType == YBotNPCType.Walk ? walkState : runState);
    }

    private bool PlayState(string statePath)
    {
        int stateHash = Animator.StringToHash(statePath);
        if (!animator.HasState(0, stateHash))
        {
            Debug.LogError($"YBotNPC: Animator 상태 '{statePath}'를 찾지 못했습니다. 상태 이름을 확인하세요.", animator);
            return false;
        }

        animator.Play(stateHash, 0, 0f);
        return true;
    }
}
