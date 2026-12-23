using System;
using System.Collections.Generic;
using System.IO;
using System.Net.WebSockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.SceneManagement;

// 음성 판정 결과 (UI·로그용)
public class VoiceResult
{
    public bool success;        // 서버가 스펠을 인식했는지
    public bool casted;         // 실제로 시전됐는지 (쿨다운·일시정지 등으로 실패할 수 있음)
    public string spellId;      // 인식된 스펠 id (= SpellData 에셋 이름)
    public string spellName;    // 인식된 스펠 이름 (한글)
    public string reason;       // 실패 이유 (서버 reject_reason / error code / NOT_CONNECTED)
    public string text;         // 서버가 들은 말 (한글)
    public string textRoman;    // 서버가 들은 말 (로마자)
}

// 음성 시전: 마이크 → 음성 서버(/ws/voice/cast) → 인식된 스펠을 SpellCaster로 시전
// - 마우스 오른쪽 버튼(pushToTalkKey)을 누르고 있는 동안 말하기, 떼면 판정
// - 말하는 동안 자막(partial), 끝나면 결과(result)를 이벤트로 알림 → VoiceSubtitleUI가 표시
// - 서버에는 '배운 스펠'만 보냄 → 배우지 않은 스펠은 인식되지 않음
// - 서버가 꺼져 있거나 끊기면 reconnectDelay초마다 다시 연결
// - [추가] 설정창(SettingsMenu)에서 고른 마이크를 사용, 바꾸면 자동으로 다시 켬
// Managers 프리팹에 붙임 (모든 스테이지 공통)
public class VoiceService : MonoBehaviour
{
    public static VoiceService Instance { get; private set; }

    [Header("서버")]
    [SerializeField] private string serverUrl = "ws://127.0.0.1:8000/ws/voice/cast";
    [SerializeField] private float reconnectDelay = 3f;     // 연결 실패 시 다시 시도 간격 (초)

    [Header("말하기")]
    [SerializeField] private KeyCode pushToTalkKey = KeyCode.Mouse1;   // 누르고 있는 동안 녹음 (마우스 오른쪽)
    [SerializeField] private float maxTalkSeconds = 4.8f;              // 서버 한도(5초)보다 조금 짧게. 넘으면 자동 종료
    [SerializeField] private int requestedSampleRate = 16000;          // 마이크에 요청하는 샘플레이트
    [SerializeField] private float chunkSeconds = 0.1f;                // 서버로 보내는 소리 조각 길이

    [Header("디버그")]
    [SerializeField] private bool logMessages = true;                  // 연결·전송·결과를 Console에 표시

    // ===== UI용 이벤트 =====
    public event Action<bool> ConnectionChanged;           // 서버 연결됨(true) / 끊김(false)
    public event Action<bool> ListeningChanged;            // 녹음 시작(true) / 끝(false)
    public event Action<string, string> PartialReceived;   // 말하는 중 자막 (한글, 로마자)
    public event Action<VoiceResult> ResultReceived;       // 최종 판정

    public bool IsConnected => ws != null && ws.State == WebSocketState.Open;
    public bool IsListening { get; private set; }
    public bool IsWaitingResult { get; private set; }

    // 연결
    private ClientWebSocket ws;
    private CancellationTokenSource life;                  // 이 컴포넌트가 꺼지면 모든 비동기 작업 취소
    private readonly Queue<(byte[] data, WebSocketMessageType type)> sendQueue =
        new Queue<(byte[], WebSocketMessageType)>();
    private bool sending;
    private bool skillsSent;                               // 서버가 스펠 목록을 갖고 있는지
    private bool skillsDirty;                              // 다음 프레임에 스펠 목록을 다시 보내야 하는지
    private bool warnedConnect;

    // 마이크
    private AudioClip mic;
    private string micDevice;                              // [추가] 사용 중인 마이크 이름 (null = 시스템 기본)
    private float micCheckTimer;                           // [추가] 설정창 마이크 변경 확인 간격
    private int micRate;
    private int micPos;                                    // 마지막으로 읽은 위치
    private readonly List<byte> pcm = new List<byte>();    // 아직 안 보낸 소리 (PCM16)
    private float talkTime;
    private int utteranceCount;
    private string currentId;                              // 지금 발화의 id ("v1", "v2" ...)

    // ─────────────────────────────────────────────
    // 생명주기
    // ─────────────────────────────────────────────

    private void OnEnable()
    {
        Instance = this;
        life = new CancellationTokenSource();
        GameEvents.SpellUnlocked += OnSpellUnlocked;
        SceneManager.sceneLoaded += OnSceneLoaded;
        StartMic();
        ConnectLoop();
    }

    private void OnDisable()
    {
        GameEvents.SpellUnlocked -= OnSpellUnlocked;
        SceneManager.sceneLoaded -= OnSceneLoaded;

        life?.Cancel();
        try { ws?.Abort(); } catch { }
        ws?.Dispose();
        ws = null;

        StopMic();
        if (Instance == this) Instance = null;
    }

    // 스펠을 새로 배웠거나 씬이 바뀌면(새 판 포함) 목록을 다시 보냄
    // 바로 보내지 않고 다음 Update에서 보내는 이유: GameManager가 Run을 만든 뒤에 읽기 위해
    private void OnSpellUnlocked(SpellData spell) => skillsDirty = true;
    private void OnSceneLoaded(Scene scene, LoadSceneMode mode) => skillsDirty = true;

    private void Update()
    {
        if (skillsDirty && IsConnected)
        {
            skillsDirty = false;
            SendSkills();
        }

        // [추가] 1초마다 설정창의 마이크 선택이 바뀌었는지 확인 (말하는 중에는 바꾸지 않음)
        micCheckTimer -= Time.unscaledDeltaTime;
        if (micCheckTimer <= 0f && !IsListening)
        {
            micCheckTimer = 1f;
            if (ResolveMicDevice() != micDevice)
            {
                StopMic();
                StartMic();
            }
        }

        bool canTalk = IsConnected && skillsSent && mic != null
                       && (GameManager.Instance == null || GameManager.Instance.IsPlaying);

        if (IsListening)
        {
            ReadMic();
            talkTime += Time.unscaledDeltaTime;

            if (!canTalk) CancelTalk();                                                  // 일시정지·연결 끊김
            else if (!Input.GetKey(pushToTalkKey) || talkTime >= maxTalkSeconds) EndTalk(); // 버튼 뗌·시간 초과
            return;
        }

        if (Input.GetKeyDown(pushToTalkKey))
        {
            if (canTalk) BeginTalk();
            else if (!IsConnected && (GameManager.Instance == null || GameManager.Instance.IsPlaying))
                ResultReceived?.Invoke(new VoiceResult { success = false, reason = "NOT_CONNECTED" });
        }
    }

    // ─────────────────────────────────────────────
    // 말하기 (start → 소리 조각 → end)
    // ─────────────────────────────────────────────

    private void BeginTalk()
    {
        currentId = "v" + (++utteranceCount);
        micPos = Microphone.GetPosition(micDevice);   // 지금부터 녹음 (버튼 누르기 전 소리는 버림)
        pcm.Clear();
        talkTime = 0f;

        EnqueueText(JsonUtility.ToJson(new ControlMsg { type = "start", id = currentId, sample_rate = micRate }));
        IsListening = true;
        ListeningChanged?.Invoke(true);
    }

    private void EndTalk()
    {
        ReadMic();
        FlushPcm();
        EnqueueText(JsonUtility.ToJson(new ControlMsg { type = "end", id = currentId }));

        IsListening = false;
        IsWaitingResult = true;
        ListeningChanged?.Invoke(false);
        if (logMessages) Debug.Log($"[Voice] {currentId} 판정 요청 ({talkTime:F1}초)");
    }

    private void CancelTalk()
    {
        if (IsConnected) EnqueueText(JsonUtility.ToJson(new ControlMsg { type = "cancel", id = currentId }));
        pcm.Clear();
        IsListening = false;
        ListeningChanged?.Invoke(false);
    }

    // ─────────────────────────────────────────────
    // 마이크
    // ─────────────────────────────────────────────

    // [추가] 설정창에서 고른 마이크 이름. 없거나 연결이 빠졌으면 null(시스템 기본)
    private static string ResolveMicDevice()
    {
        string selected = SettingsMenu.SelectedMicDevice;
        if (string.IsNullOrEmpty(selected)) return null;
        return Array.IndexOf(Microphone.devices, selected) >= 0 ? selected : null;
    }

    private void StartMic()
    {
        if (Microphone.devices.Length == 0)
        {
            Debug.LogWarning("[Voice] 마이크가 없습니다. 음성 시전을 쓸 수 없습니다.");
            return;
        }
        micDevice = ResolveMicDevice();   // [추가]
        // 2초짜리 반복 녹음 버퍼를 계속 켜 둠 (누르는 순간 바로 녹음되도록)
        mic = Microphone.Start(micDevice, true, 2, requestedSampleRate);
        micRate = mic.frequency;   // 실제 샘플레이트 (장치가 요청값을 지원하지 않으면 다를 수 있음)
        micPos = 0;
        if (logMessages) Debug.Log($"[Voice] 마이크: {(micDevice ?? "시스템 기본")} ({micRate}Hz)");
    }

    // [추가] 마이크 끄기 (장치 변경·종료 시)
    private void StopMic()
    {
        if (mic != null && Microphone.IsRecording(micDevice)) Microphone.End(micDevice);
        mic = null;
    }

    // 마지막으로 읽은 위치부터 지금까지 녹음된 소리를 읽어서 PCM16으로 쌓음
    private void ReadMic()
    {
        if (mic == null) return;
        int pos = Microphone.GetPosition(micDevice);
        if (pos < 0 || pos == micPos) return;

        float[] samples;
        if (pos > micPos)
        {
            samples = new float[pos - micPos];
            mic.GetData(samples, micPos);
        }
        else
        {
            // 반복 버퍼가 한 바퀴 돌았음: 끝부분 + 앞부분
            float[] tail = new float[mic.samples - micPos];
            mic.GetData(tail, micPos);
            float[] head = new float[pos];
            if (pos > 0) mic.GetData(head, 0);
            samples = new float[tail.Length + head.Length];
            tail.CopyTo(samples, 0);
            head.CopyTo(samples, tail.Length);
        }
        micPos = pos;

        // float(-1~1) → PCM16 리틀엔디언
        float gain = SettingsMenu.MicSensitivity;   // 설정창 마이크 입력 감도 (1 = 원래 크기)
        foreach (float f in samples)
        {
            short s = (short)Mathf.Clamp(Mathf.RoundToInt(f * gain * 32767f), -32768, 32767);
            pcm.Add((byte)(s & 0xff));
            pcm.Add((byte)((s >> 8) & 0xff));
        }

        // chunkSeconds만큼 모일 때마다 서버로 전송
        int chunkBytes = Mathf.Max(1, Mathf.RoundToInt(chunkSeconds * micRate)) * 2;
        while (pcm.Count >= chunkBytes)
        {
            EnqueueBinary(pcm.GetRange(0, chunkBytes).ToArray());
            pcm.RemoveRange(0, chunkBytes);
        }
    }

    // 남은 소리 모두 전송 (말하기 끝날 때)
    private void FlushPcm()
    {
        if (pcm.Count < 2) return;
        int n = pcm.Count / 2 * 2;
        EnqueueBinary(pcm.GetRange(0, n).ToArray());
        pcm.Clear();
    }

    // ─────────────────────────────────────────────
    // 스펠 목록
    // ─────────────────────────────────────────────

    private void SendSkills()
    {
        List<SpellData> spells = CurrentSpells();
        if (spells.Count == 0) { skillsSent = false; return; }   // 서버는 빈 목록을 받지 않음

        SkillsMsg msg = new SkillsMsg { type = "skills", skills = new SkillItem[spells.Count] };
        for (int i = 0; i < spells.Count; i++)
        {
            msg.skills[i] = new SkillItem
            {
                id = spells[i].name,                 // 에셋 이름 (SpellCaster.CastByName으로 찾음)
                name = spells[i].spellName.Trim(),   // 한글 이름 (서버가 이것과 비교)
                aliases = new string[0],
            };
        }
        EnqueueText(JsonUtility.ToJson(msg));
        skillsSent = true;
        if (logMessages) Debug.Log($"[Voice] 스펠 목록 전송 {spells.Count}개");
    }

    // 지금 판에서 배운 스펠 (타이틀 등 Run이 없으면 기본 스펠)
    private List<SpellData> CurrentSpells()
    {
        List<SpellData> list = new List<SpellData>();
        GameManager gm = GameManager.Instance;
        if (gm == null) return list;

        IEnumerable<SpellData> source = gm.Run != null ? gm.Run.UnlockOrder
                                      : gm.SpellDatabase != null ? gm.SpellDatabase.DefaultSpells
                                      : null;
        if (source == null) return list;

        foreach (SpellData s in source)
            if (s != null && !string.IsNullOrWhiteSpace(s.spellName)) list.Add(s);
        return list;
    }

    // ─────────────────────────────────────────────
    // 서버 메시지 처리
    // ─────────────────────────────────────────────

    private void HandleMessage(string json)
    {
        ServerMsg m;
        try { m = JsonUtility.FromJson<ServerMsg>(json); }
        catch { Debug.LogWarning($"[Voice] 알 수 없는 메시지: {json}"); return; }
        if (m == null) return;

        switch (m.type)
        {
            case "skills_ack":
                if (logMessages) Debug.Log($"[Voice] 서버가 스펠 {m.count}개를 받음");
                break;

            case "partial":
                if (IsListening && m.id == currentId) PartialReceived?.Invoke(m.text, m.text_roman);
                break;

            case "result":
                OnResult(m);
                break;

            case "error":
                Debug.LogWarning($"[Voice] 서버 오류 {m.code}: {m.message}");
                if (m.id == currentId && IsWaitingResult)
                {
                    IsWaitingResult = false;
                    ResultReceived?.Invoke(new VoiceResult { success = false, reason = m.code });
                }
                break;
        }
    }

    private void OnResult(ServerMsg m)
    {
        if (m.id != currentId) return;   // 이전 발화의 늦은 결과는 무시
        IsWaitingResult = false;

        VoiceResult r = new VoiceResult
        {
            success = m.success,
            spellId = m.success && m.skill != null ? m.skill.id : null,
            spellName = m.success && m.skill != null ? m.skill.name : null,
            reason = m.reject_reason,
            text = m.stt != null ? m.stt.text : "",
            textRoman = m.stt != null ? m.stt.text_roman : "",
        };

        // 인식 성공 → 조준 중인 대상에게 시전 (명령이므로 직접 호출)
        if (r.success && SpellCaster.Instance != null)
            r.casted = SpellCaster.Instance.CastByName(r.spellId);

        if (logMessages)
            Debug.Log(r.success
                ? $"[Voice] 인식: \"{r.text}\" → {r.spellName} ({(r.casted ? "시전" : "시전 안 됨")})"
                : $"[Voice] 불발: \"{r.text}\" ({r.reason})");

        ResultReceived?.Invoke(r);
    }

    // ─────────────────────────────────────────────
    // 웹소켓 (연결·보내기·받기)
    // 모두 메인 스레드에서 시작하므로, await 뒤에도 Unity 메인 스레드에서 이어서 실행됨
    // ─────────────────────────────────────────────

    private async void ConnectLoop()
    {
        CancellationToken token = life.Token;
        while (!token.IsCancellationRequested)
        {
            if (!IsConnected) await Connect(token);
            try { await Task.Delay(TimeSpan.FromSeconds(reconnectDelay), token); }
            catch (OperationCanceledException) { break; }
        }
    }

    private async Task Connect(CancellationToken token)
    {
        ws?.Dispose();
        ClientWebSocket socket = new ClientWebSocket();
        ws = socket;

        try
        {
            using (CancellationTokenSource timeout = CancellationTokenSource.CreateLinkedTokenSource(token))
            {
                timeout.CancelAfter(TimeSpan.FromSeconds(3));
                await socket.ConnectAsync(new Uri(serverUrl), timeout.Token);
            }
        }
        catch (Exception e)
        {
            if (!warnedConnect && !token.IsCancellationRequested)
            {
                Debug.LogWarning($"[Voice] 음성 서버 연결 실패: {serverUrl} ({e.Message}). {reconnectDelay}초마다 다시 시도합니다.");
                warnedConnect = true;   // 같은 경고를 계속 찍지 않게
            }
            return;
        }

        warnedConnect = false;
        if (logMessages) Debug.Log("[Voice] 음성 서버 연결됨");
        ConnectionChanged?.Invoke(true);
        skillsDirty = true;   // 연결될 때마다 스펠 목록 전송
        ReceiveLoop(socket, token);
    }

    private async void ReceiveLoop(ClientWebSocket socket, CancellationToken token)
    {
        byte[] buffer = new byte[8192];
        MemoryStream message = new MemoryStream();
        try
        {
            while (socket.State == WebSocketState.Open)
            {
                WebSocketReceiveResult r = await socket.ReceiveAsync(new ArraySegment<byte>(buffer), token);
                if (r.MessageType == WebSocketMessageType.Close) break;

                message.Write(buffer, 0, r.Count);
                if (!r.EndOfMessage) continue;   // 긴 메시지는 여러 번에 나눠 옴

                if (r.MessageType == WebSocketMessageType.Text)
                    HandleMessage(Encoding.UTF8.GetString(message.ToArray()));
                message.SetLength(0);
            }
        }
        catch (OperationCanceledException) { }
        catch (Exception e)
        {
            if (!token.IsCancellationRequested) Debug.LogWarning($"[Voice] 음성 서버 연결 끊김: {e.Message}");
        }

        if (socket == ws && !token.IsCancellationRequested) OnDisconnected();
    }

    private void OnDisconnected()
    {
        if (IsListening)
        {
            IsListening = false;
            ListeningChanged?.Invoke(false);
        }
        IsWaitingResult = false;
        skillsSent = false;
        sendQueue.Clear();
        ConnectionChanged?.Invoke(false);
    }

    private void EnqueueText(string json) => Enqueue(Encoding.UTF8.GetBytes(json), WebSocketMessageType.Text);
    private void EnqueueBinary(byte[] data) => Enqueue(data, WebSocketMessageType.Binary);

    private void Enqueue(byte[] data, WebSocketMessageType type)
    {
        if (!IsConnected) return;
        sendQueue.Enqueue((data, type));
        PumpSends();
    }

    // 웹소켓은 동시에 두 번 보낼 수 없으므로 큐에 쌓아 순서대로 하나씩 보냄
    private async void PumpSends()
    {
        if (sending) return;
        sending = true;
        try
        {
            while (sendQueue.Count > 0 && IsConnected)
            {
                (byte[] data, WebSocketMessageType type) m = sendQueue.Dequeue();
                await ws.SendAsync(new ArraySegment<byte>(m.data), m.type, true, life.Token);
            }
        }
        catch (OperationCanceledException) { }
        catch (Exception e) { Debug.LogWarning($"[Voice] 전송 실패: {e.Message}"); }
        finally { sending = false; }
    }

    // ─────────────────────────────────────────────
    // JSON 형식 (서버와 이름을 똑같이: snake_case)
    // ─────────────────────────────────────────────

    [Serializable] private class ControlMsg { public string type; public string id; public int sample_rate; }
    [Serializable] private class SkillItem { public string id; public string name; public string[] aliases; }
    [Serializable] private class SkillsMsg { public string type; public SkillItem[] skills; }
    [Serializable] private class SkillRef { public string id; public string name; }
    [Serializable] private class SttInfo { public string text; public string text_roman; }

    [Serializable]
    private class ServerMsg
    {
        public string type;
        public string id;
        public int count;              // skills_ack
        public string text;            // partial
        public string text_roman;      // partial
        public bool success;           // result
        public string reject_reason;   // result
        public SkillRef skill;         // result
        public SttInfo stt;            // result
        public string code;            // error
        public string message;         // error
    }
}