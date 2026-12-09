using UnityEngine;
// Unityの基本的な機能（MonoBehaviourなど）を使用するため

using UnityEngine.Audio;
// オーディオエフェクト（Distortion / LPF / HPF）を扱うため

using System.Collections;
// Coroutine（IEnumerator）を使用するため

using TMPro;
// TextMeshProによるUI表示を行うため

public class InteractiveSoundSystem : MonoBehaviour
{
    // ==================================================
    // AudioSource グループ定義
    // ==================================================

    public AudioSource[] A;
    // 最初に一度だけ再生される音源群A

    public AudioSource[] B;
    // メインループの中心となる音源群B

    public AudioSource[] C;
    // 条件付きで再生される音源群C

    // ==================================================
    // 状態表示用の画像
    // ==================================================

    public GameObject imageA;
    // 状態A再生中であることを示す視覚要素

    public GameObject imageB;
    // 状態B再生中であることを示す視覚要素

    public GameObject imageC;
    // 状態C再生中であることを示す視覚要素

    // ==================================================
    // パラメータ表示用テキスト
    // ==================================================

    public TMP_Text TextP;
    // pパラメータの数値表示

    public TMP_Text TextQ;
    // qパラメータの数値表示

    public TMP_Text TextR;
    // rパラメータの数値表示

    // ==================================================
    // 再生状態管理
    // ==================================================

    enum State { A, B, C }
    // 現在どの音源グループが再生中かを表す列挙型

    State currentState = State.A;
    // 初期状態はAから開始する

    // ==================================================
    // 入力カウント（B用）
    // ==================================================

    int sB = 0, tB = 0, uB = 0;
    // B再生中に押されたキー1,2,3の累積回数

    // ==================================================
    // 入力カウント（C用）
    // ==================================================

    int sC = 0, tC = 0, uC = 0;
    // C再生中に押されたキー1,2,3の累積回数

    // ==================================================
    // ピッチ制御
    // ==================================================

    float currentPitch = 1f;
    // 現在適用されている再生ピッチ

    const float INIT_PITCH = 1f;
    // 初期ピッチ（無変調）

    // ==================================================
    // 抽象パラメータ（停止条件・音量算出用）
    // ==================================================

    float p = 5f;
    // 音量・停止条件に影響する連続値パラメータ

    int q = 30;
    // 音量・停止条件に影響する整数パラメータ

    int r = 25;
    // 音量・停止条件に影響する整数パラメータ

    // ==================================================
    // 実際のエフェクト制御用パラメータ
    // ==================================================

    float volume = 1f;
    // AudioSourceに直接適用される音量

    float distortion = 0f;
    // DistortionFilterの歪み量

    float highFreq = 1f;
    // HighPassFilterの正規化パラメータ

    float lowFreq = 1f;
    // LowPassFilterの正規化パラメータ

    // ==================================================
    // 初期値定数
    // ==================================================

    const float INIT_VOLUME = 1f;
    // 初期音量

    const float INIT_DISTORTION = 0f;
    // 初期歪み量

    const float INIT_HIGHFREQ = 1f;
    // 初期高域値

    const float INIT_LOWFREQ = 1f;
    // 初期低域値

    float clipLength;
    // 再生時間基準として使うクリップの長さ

    void Awake()
    {
        // オブジェクト生成直後に呼ばれる初期化処理

        ResetAllAudioParameters();
        // すべての音響パラメータを完全初期化する
    }

    void Start()
    {
        // シーン開始時に一度だけ呼ばれる

        clipLength = A[0].clip.length;
        // グループAの最初の音源の長さを取得

        StartCoroutine(MainLoop());
        // 音源再生を制御するメインループを開始
    }

    void Update()
    {
        // 毎フレーム実行される更新処理

        HandleCounts();
        // 入力回数を状態別にカウント

        HandlePitchInput();
        // ピッチに影響する入力を処理

        HandleParameters();
        // p,q,rの増減入力を処理

        UpdateParameters();
        // UIテキストと色を更新

        ApplyRealtimeAudioParameters();
        // 再生中の音源にエフェクトを即時反映

        HandleEffects();
        // エフェクトパラメータの入力処理

        ApplyRealtimePitch();
        // 再生中の音源にピッチを即時反映

        // ------------------
        // 状態Aの即時停止条件
        // ------------------

        if (currentState == State.A)
        {
            // A再生中にキー入力があった場合

            if (Input.GetKeyDown(KeyCode.Alpha1) ||
                Input.GetKeyDown(KeyCode.Alpha2) ||
                Input.GetKeyDown(KeyCode.Alpha3))
                StopAll();
            // すべての再生と処理を停止
        }

        // ------------------
        // 状態Bの即時停止条件
        // ------------------

        if (currentState == State.B)
        {
            // 入力回数が上限を超えた場合

            if (sB >= 31 || tB >= 31 || uB >= 6)
                StopAll();
        }

        // ------------------
        // 状態Cの即時停止条件
        // ------------------

        if (currentState == State.C)
        {
            // C再生中の入力上限判定

            if (sC >= 5 || tC >= 5 || uC >= 1)
                StopAll();
        }

        // ------------------
        // p,q,r 共通停止条件
        // ------------------

        if (CheckPQRStop())
            StopAll();
    }

    // ==================================================
    // メイン再生ループ
    // ==================================================

    IEnumerator MainLoop()
    {
        // Aは一度だけ再生

        yield return PlayA();

        // 以降はBとCを交互に再生し続ける

        while (true)
        {
            yield return PlayB();
            yield return PlayC();
        }
    }

    // ==================================================
    // 再生完了待機処理
    // ==================================================

    IEnumerator WaitUntilFinished(AudioSource[] group)
    {
        // グループ内のいずれかが再生中かを監視

        bool playing = true;

        while (playing)
        {
            playing = false;

            foreach (var a in group)
            {
                if (a.isPlaying)
                {
                    playing = true;
                    break;
                }
            }

            yield return null;
            // 次のフレームまで待機
        }
    }

    AudioSource[] GetCurrentGroup()
    {
        // 現在の状態に応じた音源グループを返す

        if (currentState == State.A) return A;
        if (currentState == State.B) return B;
        if (currentState == State.C) return C;

        return null;
    }

    IEnumerator OverlapPlay(
        AudioSource[] from,
        AudioSource[] to,
        float overlapTime)
    {
        // 指定された重なり時間だけ待つ

        yield return new WaitForSeconds(overlapTime);

        // 前のグループを停止

        foreach (var a in from)
        {
            a.Stop();
        }
    }

    IEnumerator PlayA()
    {
        // 状態をAに設定

        currentState = State.A;

        ShowImage(imageA);
        // A用の画像を表示

        PlayGroup(A, currentPitch);
        // Aグループを現在ピッチで再生

        yield return new WaitForSeconds(A[0].clip.length - 1f);
        // クリップ終了直前まで待機

        yield return StartCoroutine(
            OverlapPlay(A, B, 1f));
        // Bへの遷移時にオーバーラップ処理

        StopGroup(A);
        // Aグループを停止
    }

    IEnumerator PlayB()
    {
        // ピッチを1に近づけて緩和

        currentPitch = 1f + (currentPitch - 1f) / 2f;

        currentState = State.B;
        // 状態をBに変更

        ResetBCounts();
        // B用入力カウントを初期化

        ShowImage(imageB);
        // B用画像を表示

        PlayGroup(B, currentPitch);
        // Bグループを再生

        yield return new WaitForSeconds(B[0].clip.length - 1f);

        yield return StartCoroutine(
            OverlapPlay(B, C, 1f));

        StopGroup(B);
    }

    IEnumerator PlayC()
    {
        currentState = State.C;
        // 状態をCに変更

        if (sB == 0 && tB == 0 && uB == 0)
        {
            // Bで入力が一切なかった場合は即停止

            StopAll();
            yield break;
        }

        ResetCCounts();
        // C用入力カウントを初期化

        ShowImage(imageC);
        // C用画像を表示

        PlayGroup(C, currentPitch);
        // Cグループを再生

        yield return new WaitForSeconds(C[0].clip.length - 1f);

        yield return StartCoroutine(
            OverlapPlay(C, B, 1f)
        );

        StopGroup(C);
    }

    // ==================================================
    // 入力カウント処理
    // ==================================================

    void HandleCounts()
    {
        // 数字キー1が押された場合
        if (Input.GetKeyDown(KeyCode.Alpha1))
        {
            // B再生中ならB用カウントを増加
            if (currentState == State.B) sB++;

            // C再生中ならC用カウントを増加
            if (currentState == State.C) sC++;
        }

        // 数字キー2が押された場合
        if (Input.GetKeyDown(KeyCode.Alpha2))
        {
            // B再生中ならB用カウントを増加
            if (currentState == State.B) tB++;

            // C再生中ならC用カウントを増加
            if (currentState == State.C) tC++;
        }

        // 数字キー3が押された場合
        if (Input.GetKeyDown(KeyCode.Alpha3))
        {
            // B再生中ならB用カウントを増加
            if (currentState == State.B) uB++;

            // C再生中ならC用カウントを増加
            if (currentState == State.C) uC++;
        }
    }

    // ==================================================
    // ピッチ入力処理
    // ==================================================

    void HandlePitchInput()
    {
        // キー1入力で微量のピッチ変化（s系）
        if (Input.GetKeyDown(KeyCode.Alpha1))
            currentPitch += (0.001f * (sB + sC));
        // B・C両方の累積入力数が影響する

        // キー2入力で微量のピッチ変化（t系）
        if (Input.GetKeyDown(KeyCode.Alpha2))
            currentPitch += (0.001f * (tB + tC));

        // キー3入力で大きめのピッチ変化（u系）
        if (Input.GetKeyDown(KeyCode.Alpha3))
            currentPitch += (0.05f * (uB + uC));
    }

    // ==================================================
    // 再生中音源へのリアルタイムピッチ反映
    // ==================================================

    void ApplyRealtimePitch()
    {
        // 現在再生中のグループを取得
        AudioSource[] group = GetCurrentGroup();

        // グループが存在しなければ何もしない
        if (group == null) return;

        // グループ内すべてのAudioSourceに対して
        foreach (var a in group)
        {
            // 再生中のものだけにピッチを反映
            if (a.isPlaying)
                a.pitch = currentPitch;
        }
    }

    // ==================================================
    // 抽象パラメータ p, q, r の入力処理
    // ==================================================

    void HandleParameters()
    {
        // p を減少
        if (Input.GetKeyDown(KeyCode.Alpha4)) p -= 0.1f;

        // p を増加
        if (Input.GetKeyDown(KeyCode.Alpha5)) p += 0.1f;

        // q を減少
        if (Input.GetKeyDown(KeyCode.Alpha6)) q -= 1;

        // q を増加
        if (Input.GetKeyDown(KeyCode.Alpha7)) q += 1;

        // r を減少
        if (Input.GetKeyDown(KeyCode.Alpha8)) r -= 1;

        // r を増加
        if (Input.GetKeyDown(KeyCode.Alpha9)) r += 1;

        // p の範囲制限
        p = Mathf.Clamp(p, 0f, 10f);

        // q の範囲制限
        q = Mathf.Clamp(q, 10, 50);

        // r の範囲制限
        r = Mathf.Clamp(r, 0, 40);
    }

    // ==================================================
    // UI表示更新
    // ==================================================

    void UpdateParameters()
    {
        // 数値をテキストとして表示
        TextP.text = $"{p:F1}";
        TextQ.text = $"{q}";
        TextR.text = $"{r}";

        // 危険域に入った場合は文字色を赤にする
        TextP.color = (p < 2f || p >= 8.1f) ? Color.red : Color.black;
        TextQ.color = (q < 18f || q >= 41f) ? Color.red : Color.black;
        TextR.color = (r < 5f || r >= 30) ? Color.red : Color.black;
    }

    // ==================================================
    // 再生中音源へのリアルタイムエフェクト反映
    // ==================================================

    void ApplyRealtimeAudioParameters()
    {
        // 現在再生中のグループを取得
        AudioSource[] group = GetCurrentGroup();

        // 再生中グループがなければ処理しない
        if (group == null) return;

        foreach (var a in group)
        {
            if (a == null) continue;

            // ===== 音量 =====
            a.volume = CalcVolume();
            // p,q,r から計算された音量を反映

            // ===== 歪み =====
            var dist = a.GetComponent<AudioDistortionFilter>();
            if (dist != null)
                dist.distortionLevel = Mathf.Clamp01(distortion);

            // ===== ハイパス（低域カット） =====
            float h = Mathf.Clamp01(highFreq);
            var hp = a.GetComponent<AudioHighPassFilter>();
            if (hp != null)
            {
                hp.cutoffFrequency =
                    Mathf.Lerp(20f, 300f, h);
            }

            // ===== ローパス（高域カット） =====
            float l = Mathf.Clamp01(lowFreq);
            var lp = a.GetComponent<AudioLowPassFilter>();
            if (lp != null)
            {
                lp.cutoffFrequency =
                    Mathf.Lerp(22000f, 3000f, l);
            }
        }
    }

    // ==================================================
    // エフェクト入力処理
    // ==================================================

    void HandleEffects()
    {
        // 現在の音量を再計算
        volume = CalcVolume();

        bool changed = false;
        // 将来拡張用のフラグ（現状は未使用）

        // ----- 歪み -----

        if (Input.GetKeyDown(KeyCode.Alpha4))
        {
            distortion -= 0.06f;
            changed = true;
        }

        if (Input.GetKeyDown(KeyCode.Alpha5))
        {
            distortion += 0.06f;
            changed = true;
        }

        // ----- 高周波 -----

        if (Input.GetKeyDown(KeyCode.Alpha6))
        {
            highFreq -= 0.03f;
            changed = true;
        }

        if (Input.GetKeyDown(KeyCode.Alpha7))
        {
            highFreq += 0.03f;
            changed = true;
        }

        // ----- 低周波 -----

        if (Input.GetKeyDown(KeyCode.Alpha8))
        {
            lowFreq -= 0.03f;
            changed = true;
        }

        if (Input.GetKeyDown(KeyCode.Alpha9))
        {
            lowFreq += 0.03f;
            changed = true;
        }
    }

    // ==================================================
    // 全音響パラメータ初期化
    // ==================================================

    void ResetAllAudioParameters()
    {
        // ピッチ初期化
        currentPitch = INIT_PITCH;

        // 音量初期化
        volume = INIT_VOLUME;

        // 歪み初期化
        distortion = INIT_DISTORTION;

        // フィルタ初期化
        highFreq = INIT_HIGHFREQ;
        lowFreq = INIT_LOWFREQ;

        // 各グループに初期値を適用
        ResetGroup(A);
        ResetGroup(B);
        ResetGroup(C);
    }

    // ==================================================
    // グループ単位の初期化
    // ==================================================

    void ResetGroup(AudioSource[] group)
    {
        foreach (var a in group)
        {
            if (a == null) continue;

            // ピッチ初期化
            a.pitch = INIT_PITCH;

            // 音量初期化
            a.volume = INIT_VOLUME;

            // 歪み初期化
            var dist = a.GetComponent<AudioDistortionFilter>();
            if (dist != null)
                dist.distortionLevel = INIT_DISTORTION;

            // ハイパス初期化（事実上オフ）
            var hp = a.GetComponent<AudioHighPassFilter>();
            if (hp != null)
                hp.cutoffFrequency = 20f;

            // ローパス初期化（事実上オフ）
            var lp = a.GetComponent<AudioLowPassFilter>();
            if (lp != null)
                lp.cutoffFrequency = 22000f;
        }
    }

    // ==================================================
    // グループ再生処理
    // ==================================================

    void PlayGroup(AudioSource[] group, float pitch)
    {
        foreach (var a in group)
        {
            // ピッチ設定
            a.pitch = pitch;

            // 音量設定
            a.volume = CalcVolume();

            // 各種エフェクト適用
            ApplyDistortion(a);
            ApplyHighFreq(a);
            ApplyLowFreq(a);

            // 再生開始
            a.Play();
        }
    }

    // ==================================================
    // グループ停止処理
    // ==================================================

    void StopGroup(AudioSource[] group)
    {
        foreach (var a in group) a.Stop();
    }

    // ==================================================
    // 音量計算
    // ==================================================

    float CalcVolume()
    {
        // p の中心値からの距離
        float dp = Mathf.Abs(p - 5f) / 5f;

        // q の中心値からの距離
        float dq = Mathf.Abs(q - 30f) / 20f;

        // r の中心値からの距離
        float dr = Mathf.Abs(r - 25f) / 25f;

        // 三者の平均から音量を算出
        return Mathf.Clamp01(1f - ((dp + dq + dr) / 3f));
    }

    // ==================================================
    // 停止条件判定
    // ==================================================

    bool CheckPQRStop()
    {
        return
            p <= 1.9f || p >= 8.1f ||
            (q >= 10 && q <= 17) || q >= 41 ||
            r <= 4 || r >= 31;
    }

    // ==================================================
    // カウント初期化
    // ==================================================

    void ResetBCounts() { sB = tB = uB = 0; }
    // B用入力カウントをリセット

    void ResetCCounts() { sC = tC = uC = 0; }
    // C用入力カウントをリセット

    // ==================================================
    // 画像表示制御
    // ==================================================

    void ShowImage(GameObject img)
    {
        // すべて非表示
        imageA.SetActive(false);
        imageB.SetActive(false);
        imageC.SetActive(false);

        // 対応する画像のみ表示
        img.SetActive(true);
    }

    // ==================================================
    // 個別エフェクト適用
    // ==================================================

    void ApplyDistortion(AudioSource a)
    {
        var d = a.GetComponent<AudioDistortionFilter>();
        if (!d) d = a.gameObject.AddComponent<AudioDistortionFilter>();
        d.distortionLevel = Mathf.Clamp01(distortion);
    }

    void ApplyHighFreq(AudioSource a)
    {
        var h = a.GetComponent<AudioHighPassFilter>();
        if (!h) h = a.gameObject.AddComponent<AudioHighPassFilter>();
        h.cutoffFrequency = Mathf.Clamp01(highFreq);
    }

    void ApplyLowFreq(AudioSource a)
    {
        var h = a.GetComponent<AudioLowPassFilter>();
        if (!h) h = a.gameObject.AddComponent<AudioLowPassFilter>();
        h.cutoffFrequency = Mathf.Clamp01(lowFreq);
    }

    // ==================================================
    // 全停止処理
    // ==================================================

    void StopAll()
    {
        // すべてのコルーチンを停止
        StopAllCoroutines();

        // 全グループ停止
        StopGroup(A);
        StopGroup(B);
        StopGroup(C);
    }
}
