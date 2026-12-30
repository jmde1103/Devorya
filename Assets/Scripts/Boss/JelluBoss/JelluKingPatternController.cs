using System.Collections;
using UnityEngine;


// =====================================================
// 젤루 킹 전용 전투 패턴
// =====================================================

[DisallowMultipleComponent]
public sealed class JelluKingPatternController :
    MonoBehaviour,
    IBossAttackChancePattern
{
    [Header("Jellu King Summon")]

    [SerializeField]
    private JelluKingOrbSummon orbSummon;

    [SerializeField]
    private bool enableOrbSummon = true;


    private bool ResolveOrbSummon()
    {
        if (orbSummon == null)
        {
            orbSummon =
                GetComponent<JelluKingOrbSummon>();
        }

        return orbSummon != null &&
               orbSummon.isActiveAndEnabled;
    }


    public bool CanStart(
        BossBattleController boss)
    {
        if (boss == null || !boss.CanJumpHome())
        {
            return false;
        }

        if (enableOrbSummon &&
            (!ResolveOrbSummon() ||
             boss.SummonData == null))
        {
            Debug.LogWarning(
                "[JelluKing] 구체 또는 소환 데이터 확인",
                this
            );

            return false;
        }

        return true;
    }


    // =====================================================
    // Attack Chance 종료 후 행동
    // =====================================================

    public IEnumerator PlayAfterEnd(
        BossBattleController boss)
    {
        Debug.Log(
            "[JelluKing] 배경 복귀 및 구체 소환 시작",
            this
        );


        // 점프와 구체 발사 동시 진행

        var jump = boss.JumpHome(
            () => OnTakeoff(boss)
        );

        while (jump.MoveNext())
        {
            yield return jump.Current;
        }


        // 구체 비행 및 Splash 종료 대기

        while (boss != null &&
               boss.IsInitialized &&
               orbSummon != null &&
               orbSummon.IsPlaying)
        {
            yield return null;
        }


        // 기물 Born 또는 Fade In 완료 대기

        float waitTime = 0f;

        while (boss != null &&
               boss.IsInitialized &&
               boss.SummonBattleManager != null &&
               !boss.SummonBattleManager.IsBattleEnded &&
               boss.SummonBattleManager
                   .IsBossSummonAppearancePlaying)
        {
            waitTime += Time.deltaTime;

            if (waitTime >= 10f)
            {
                Debug.LogWarning(
                    "[JelluKing] 기물 등장 연출 대기 시간 초과",
                    this
                );

                break;
            }

            yield return null;
        }

        Debug.Log(
            "[JelluKing] 소환 패턴 종료",
            this
        );
    }


    // =====================================================
    // Takeoff
    // =====================================================

    private void OnTakeoff(
        BossBattleController boss)
    {
        if (!isActiveAndEnabled ||
            !enableOrbSummon ||
            !ResolveOrbSummon())
        {
            return;
        }

        Debug.Log(
            "[JelluKing] Takeoff | 구체 발사",
            this
        );

        orbSummon.Begin(boss);
    }
}