using UnityEngine;
using UnityEngine.SceneManagement;

// Scene Bootstrap chi dung de khoi tao NetworkManager mot lan roi chuyen sang man chon kich ban
public class BootstrapLoader : MonoBehaviour
{
    // TAM THOI de test XR: true = trong Editor, Bootstrap se chuyen thang sang DemoScene. Dat false (hoac xoa khoi file) sau khi test xong.
    private const bool TEST_XR_IN_DEMO_SCENE = false;

    void Start()
    {
#if UNITY_EDITOR
        if (TEST_XR_IN_DEMO_SCENE)
        {
            SceneManager.LoadScene("DemoScene");
            return;
        }
#endif
        if (TryHostDirectly())
        {
            return;
        }

        SceneManager.LoadScene(Constants.SCENE_SCENARIO_SETUP);
    }

    // Virtual player MPPM bo qua playModeStartScene, vao thang scene dang mo cua Editor chinh -> khong co NetworkSession (KI-24).
    // Chot chan luc chay: scene dau tien khong phai Bootstrap thi nap Bootstrap truoc. Build da co Bootstrap o index 0 nen khong anh huong.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void EnsureBootstrapLoadedFirst()
    {
        string activeScene = SceneManager.GetActiveScene().name;

        if (activeScene != Constants.SCENE_BOOTSTRAP)
        {
            SceneManager.LoadScene(Constants.SCENE_BOOTSTRAP);
        }
    }

    // Payload rong -> server tu chon nhan vat / vu khi dau catalog (NetworkSession.OnConnectionApproval).
    // StartHost tu nap Gameplay; that bai (vd cong bi chiem) thi tra false de ve Setup hien loi
    private static bool TryHostDirectly()
    {
        NetworkSession session = NetworkSession.Instance;
        if (session == null || !session.SkipsScenarioSetup)
        {
            return false;
        }

        ushort port = (ushort)PlayerPrefs.GetInt(Constants.PREFS_LAST_PORT, Constants.DEFAULT_PORT);
        return session.StartHost(new ConnectionPayload(), port);
    }
}
