using System.Collections;
using UnityEngine;

namespace Underlab.Defense
{
    /// <summary>
    /// Runner riêng cho Showcase_Boss2_VFX.unity để test 2 cảnh:
    /// 1) Cầu lửa (có lõi đá và không lõi đá) lao chéo xuống vòm base (tỉ lệ 1/2 vòm).
    /// 2) Boss 2 (cast_fire) phóng 2 đợt Boss2_CrystalAttack liên tiếp cách nhau 0.6s chạy tới vòm.
    /// Chỉ Instantiate từ prefab có sẵn, không tạo VFX bằng code.
    /// </summary>
    public class Boss2NewVfxTestRunner : MonoBehaviour
    {
        [Header("Cảnh 1: Cầu lửa lao chéo (có lõi & không lõi)")]
        public GameObject meteorPrefab;
        public Transform meteorStartA;
        public Transform meteorTargetA;
        public Transform meteorStartB;
        public Transform meteorTargetB;
        public float meteorSpeed = 7.5f;

        [Header("Cảnh 2: Boss2_CrystalAttack (2 đợt cách 0.6s)")]
        public GameObject crystalAttackPrefab;
        public Transform crystalSpawnPoint;
        public Transform crystalSpawnPointFlipped;
        public float crystalWaveInterval = 0.6f;

        private GameObject activeMeteorWithCore;
        private GameObject activeMeteorNoCore;

        private void Start()
        {
            StartCoroutine(LoopDemo());
        }

        private IEnumerator LoopDemo()
        {
            while (true)
            {
                LaunchMeteors();
                StartCoroutine(FireCrystalVolley());
                yield return new WaitForSeconds(3.2f);
            }
        }

        public void LaunchMeteors()
        {
            if (activeMeteorWithCore) Destroy(activeMeteorWithCore);
            if (activeMeteorNoCore) Destroy(activeMeteorNoCore);

            if (meteorPrefab && meteorStartA && meteorTargetA)
            {
                activeMeteorWithCore = Instantiate(meteorPrefab, meteorStartA.position, Quaternion.identity);
                StartCoroutine(FlyMeteor(activeMeteorWithCore, meteorStartA.position, meteorTargetA.position));
            }
            if (meteorPrefab && meteorStartB && meteorTargetB)
            {
                activeMeteorNoCore = Instantiate(meteorPrefab, meteorStartB.position, Quaternion.identity);
                var core = activeMeteorNoCore.transform.Find("RockCore");
                if (core) core.gameObject.SetActive(false);
                StartCoroutine(FlyMeteor(activeMeteorNoCore, meteorStartB.position, meteorTargetB.position));
            }
        }

        private IEnumerator FlyMeteor(GameObject go, Vector3 from, Vector3 to)
        {
            float dist = Vector3.Distance(from, to);
            float dur = dist / Mathf.Max(0.5f, meteorSpeed);
            Vector3 dir = (to - from).normalized;
            float angle = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg;
            float t = 0f;
            while (t < dur && go)
            {
                t += Time.deltaTime;
                float u = Mathf.Clamp01(t / dur);
                go.transform.position = Vector3.Lerp(from, to, u);
                go.transform.rotation = Quaternion.Euler(0f, 0f, angle);
                yield return null;
            }
        }

        public IEnumerator FireCrystalVolley()
        {
            if (!crystalAttackPrefab) yield break;
            if (crystalSpawnPoint)
            {
                // Boss quay TRÁI -> sinh trực tiếp Crystals front attack với xoay Y = 180° (bắn sang -X, tinh thể dựng +Y)
                var w1 = Instantiate(crystalAttackPrefab, crystalSpawnPoint.position, crystalSpawnPoint.rotation);
                w1.transform.localScale = crystalSpawnPoint.localScale;
                yield return new WaitForSeconds(crystalWaveInterval);
                var w2 = Instantiate(crystalAttackPrefab, crystalSpawnPoint.position, crystalSpawnPoint.rotation);
                w2.transform.localScale = crystalSpawnPoint.localScale;
            }
            if (crystalSpawnPointFlipped)
            {
                // Boss quay PHẢI -> sinh trực tiếp với xoay (0, 0, 0) (bắn sang +X, tinh thể dựng +Y)
                var wf = Instantiate(crystalAttackPrefab, crystalSpawnPointFlipped.position, crystalSpawnPointFlipped.rotation);
                wf.transform.localScale = crystalSpawnPointFlipped.localScale;
            }
        }
    }
}
