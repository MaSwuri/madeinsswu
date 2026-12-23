using System;
using System.Diagnostics;
using System.IO;
using System.Net.Sockets;
using UnityEngine;
using Debug = UnityEngine.Debug;

// 빌드한 게임에서 음성 서버(server.exe)를 창 없이 켜고, 게임이 끝나면 끔
// - 위치: 게임 exe와 같은 폴더의 Server/server.exe (Server/build_server.bat으로 만든 dist/server 폴더)
// - 이미 켜진 서버가 있으면 새로 켜지 않음
// - Unity 에디터에서는 아무것도 하지 않음 (서버를 직접 켜서 사용)
// - 연결은 VoiceService가 몇 초마다 다시 시도하므로, 서버가 준비되면 자동으로 이어짐
// - 게임이 강제 종료돼도 서버가 게임 프로세스를 지켜보다가 스스로 꺼짐 (--parent-pid)
// Managers 프리팹에 붙임
public class VoiceServerLauncher : MonoBehaviour
{
    [SerializeField] private string serverPath = "Server/server.exe";   // 게임 exe 폴더 기준
    [SerializeField] private int port = 8000;                           // VoiceService의 Server Url과 같은 포트
    [SerializeField, Min(1f)] private float startupTimeout = 90f;       // 이 시간(초)이 지나도 연결되지 않으면 '준비 중' 표시를 그만둠

    private static VoiceServerLauncher instance;

    private Process process;
    private float startedAt;
    private bool connectedOnce;

    // 서버를 켰고 아직 처음 연결되기 전 (안내 문구용)
    public static bool IsStarting => instance != null && instance.CheckStarting();

    private void Awake()
    {
        if (instance != null) return;   // 중복 Managers
        instance = this;
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
        Launch();
#endif
    }

    private void Update()
    {
        if (!connectedOnce && VoiceService.Instance != null && VoiceService.Instance.IsConnected) connectedOnce = true;
    }

    private void Launch()
    {
        if (IsPortOpen())
        {
            Debug.Log("[VoiceServer] 이미 켜진 음성 서버를 사용합니다.");
            return;
        }

        string exe = Path.GetFullPath(Path.Combine(Application.dataPath, "..", serverPath));
        if (!File.Exists(exe))
        {
            Debug.LogError($"[VoiceServer] 음성 서버를 찾을 수 없습니다: {exe}");
            return;
        }

        try
        {
            process = Process.Start(new ProcessStartInfo
            {
                FileName = exe,
                Arguments = $"--port {port} --parent-pid {Process.GetCurrentProcess().Id}",
                WorkingDirectory = Path.GetDirectoryName(exe),
                UseShellExecute = false,
                CreateNoWindow = true,
            });
            startedAt = Time.realtimeSinceStartup;
            Debug.Log($"[VoiceServer] 음성 서버를 켰습니다: {exe}");
        }
        catch (Exception e)
        {
            Debug.LogError($"[VoiceServer] 음성 서버를 켜지 못했습니다: {e.Message}");
        }
    }

    private bool IsPortOpen()
    {
        try
        {
            using (TcpClient client = new TcpClient())
                return client.ConnectAsync("127.0.0.1", port).Wait(300) && client.Connected;
        }
        catch { return false; }   // 연결 거부 = 서버가 없음
    }

    private bool CheckStarting()
    {
        if (process == null || connectedOnce || Time.realtimeSinceStartup - startedAt > startupTimeout) return false;
        try { return !process.HasExited; }
        catch { return false; }
    }

    private void OnApplicationQuit() => Stop();

    private void OnDestroy()
    {
        if (instance != this) return;
        Stop();
        instance = null;
    }

    // 직접 켠 서버만 끔
    private void Stop()
    {
        if (process == null) return;
        try { if (!process.HasExited) process.Kill(); }
        catch (Exception e) { Debug.LogWarning($"[VoiceServer] 음성 서버를 끄지 못했습니다: {e.Message}"); }
        process.Dispose();
        process = null;
    }
}
