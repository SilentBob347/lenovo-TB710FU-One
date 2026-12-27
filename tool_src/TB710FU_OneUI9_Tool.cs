// TB710FU One UI 9.0 All-in-One Installer, Diagnostics, Backup & Restore Tool (v1.0)
// Target: Lenovo Xiaoxin Pad Pro GT 11.1 / Yoga Tab (TB710FU, PRC & ROW)
// Built with native Windows .NET Framework 4.x WinForms (zero external runtime dependencies)
// License: MIT (Open-source, readable single-file source included in release)

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Management;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using System.Xml;

namespace TB710FUOneUI9Tool
{
    internal static class Program
    {
        [STAThread]
        private static void Main()
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new MainForm());
        }
    }

    internal sealed class ProgramItem
    {
        public string Filename;
        public long NumSectors;
        public int Lun;
        public long StartSector;
    }

    internal sealed class GptEntry
    {
        public long First;
        public long Last;
        public ulong Attr;
    }

    public sealed class MainForm : Form
    {
        // Expected TB710FU ZUI 17.5.04.025 pvmfw digest (verified on PRC & ROW)
        private const string ExpectedPvmfwHex = "5ffd1da05a22aa1b30179101fcaef23ad24df3e79f0407026a67ad809a445353";

        private string _baseDir;
        private string _romDir;
        private CancellationTokenSource _cts;
        private bool _busy;

        // Palette
        private static readonly Color BgMain = Color.FromArgb(245, 247, 251);
        private static readonly Color BgCard = Color.White;
        private static readonly Color BorderCol = Color.FromArgb(220, 226, 236);
        private static readonly Color PrimaryBlue = Color.FromArgb(24, 100, 214);
        private static readonly Color PrimaryHover = Color.FromArgb(18, 82, 184);
        private static readonly Color SuccessGreen = Color.FromArgb(22, 138, 72);
        private static readonly Color WarnAmber = Color.FromArgb(196, 114, 12);
        private static readonly Color DangerRed = Color.FromArgb(198, 40, 40);
        private static readonly Color TextMain = Color.FromArgb(28, 34, 46);
        private static readonly Color TextSub = Color.FromArgb(95, 106, 124);

        // Header controls
        private Label _lblRomPath;
        private Label _lblPathWarn;
        private Label _lblAdbStatus;
        private Label _lblEdlStatus;
        private Button _btnRefresh;
        private Button _btnPickRom;

        // Tabs
        private TabControl _tabs;

        // Tab 1: Diagnostics
        private TextBox _txtDiagSummary;
        private Button _btnDiagAdb;
        private Button _btnCheckEdlOnly;
        private Button _btnInstallDriver;
        private Button _btnRebootEdl;

        // Tab 2: Backup & Restore
        private TextBox _txtBackupDir;
        private CheckBox _chkBkMedia;
        private CheckBox _chkBkDocs;
        private CheckBox _chkBkApks;
        private CheckBox _chkBkSettings;
        private Button _btnStartBackup;
        private Button _btnStartRestore;

        // Tab 3: Flash
        private RadioButton _rbPrc;
        private RadioButton _rbRow;
        private RadioButton _rbWipe;
        private RadioButton _rbNoWipe;
        private RadioButton _rbNoRoot;
        private RadioButton _rbKsu;
        private Button _btnVerifyFiles;
        private Button _btnStartFlash;

        // Tab 4: Optional Root Helper
        private Button _btnInstallKsuApk;
        private Button _btnPushRootMods;
        private Button _btnRebootNormal;

        // Bottom status & log
        private ProgressBar _progress;
        private Label _lblStatus;
        private Button _btnCancel;
        private Button _btnSaveLog;
        private TextBox _txtLog;

        public MainForm()
        {
            _baseDir = AppDomain.CurrentDomain.BaseDirectory.TrimEnd('\\', '/');
            _romDir = DetectRomDirectory(_baseDir);

            Text = "TB710FU One UI 9.0 통합 설치·백업·복원 도구 v1.0";
            Size = new Size(980, 760);
            MinimumSize = new Size(900, 680);
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = BgMain;
            Font = new Font("Malgun Gothic", 9.5f, FontStyle.Regular);
            ForeColor = TextMain;

            BuildUi();
            Shown += async (s, e) =>
            {
                CheckPathWarning();
                await RefreshConnectionStatusAsync();
            };
        }

        private string DetectRomDirectory(string startDir)
        {
            if (File.Exists(Path.Combine(startDir, "rawprogram-tb710-oneui9.xml")) &&
                Directory.Exists(Path.Combine(startDir, "images")))
                return startDir;

            try
            {
                foreach (var sub in Directory.GetDirectories(startDir))
                {
                    if (File.Exists(Path.Combine(sub, "rawprogram-tb710-oneui9.xml")) &&
                        Directory.Exists(Path.Combine(sub, "images")))
                        return sub;
                }
            }
            catch { }
            return startDir;
        }

        private void BuildUi()
        {
            // --- Top Header Panel ---
            var header = new Panel
            {
                Dock = DockStyle.Top,
                Height = 112,
                BackColor = BgCard,
                Padding = new Padding(18, 12, 18, 10)
            };
            header.Paint += (s, e) =>
            {
                using (var pen = new Pen(BorderCol))
                    e.Graphics.DrawLine(pen, 0, header.Height - 1, header.Width, header.Height - 1);
            };

            var lblTitle = new Label
            {
                Text = "TB710FU One UI 9.0 (Android 17) 통합 설치 · 백업 · 복원 도구",
                Font = new Font("Malgun Gothic", 13.5f, FontStyle.Bold),
                ForeColor = PrimaryBlue,
                Location = new Point(18, 10),
                AutoSize = true
            };
            var lblSub = new Label
            {
                Text = "레노버 샤오신패드 프로 GT 11.1 / Yoga Tab (PRC·ROW 공용) | 돌비·갤러리 AI·세컨드 스크린·펜·보안 폴더 본체 완비",
                Font = new Font("Malgun Gothic", 8.8f),
                ForeColor = TextSub,
                Location = new Point(20, 38),
                AutoSize = true
            };

            _lblRomPath = new Label
            {
                Text = "롬 폴더: " + _romDir,
                Location = new Point(20, 62),
                Size = new Size(560, 20),
                ForeColor = TextMain,
                AutoEllipsis = true
            };
            _btnPickRom = MakeSecondaryButton("폴더 변경", 84, 26);
            _btnPickRom.Location = new Point(588, 58);
            _btnPickRom.Click += (s, e) => PickRomFolder();

            _lblAdbStatus = new Label
            {
                Text = "ADB: 확인 중...",
                Location = new Point(688, 14),
                Size = new Size(165, 22),
                Font = new Font("Malgun Gothic", 9f, FontStyle.Bold),
                ForeColor = TextSub
            };
            _lblEdlStatus = new Label
            {
                Text = "9008(EDL): 확인 중...",
                Location = new Point(688, 38),
                Size = new Size(165, 22),
                Font = new Font("Malgun Gothic", 9f, FontStyle.Bold),
                ForeColor = TextSub
            };
            _btnRefresh = MakeSecondaryButton("연결 새로고침", 98, 28);
            _btnRefresh.Location = new Point(856, 20);
            _btnRefresh.Click += async (s, e) => await RefreshConnectionStatusAsync();

            _lblPathWarn = new Label
            {
                Location = new Point(20, 86),
                Size = new Size(920, 20),
                Font = new Font("Malgun Gothic", 8.8f, FontStyle.Bold),
                ForeColor = DangerRed,
                Visible = false
            };

            header.Controls.AddRange(new Control[] { lblTitle, lblSub, _lblRomPath, _btnPickRom, _lblAdbStatus, _lblEdlStatus, _btnRefresh, _lblPathWarn });

            // --- Bottom Progress + Log Panel ---
            var bottom = new Panel
            {
                Dock = DockStyle.Bottom,
                Height = 205,
                BackColor = BgCard,
                Padding = new Padding(14, 8, 14, 10)
            };
            bottom.Paint += (s, e) =>
            {
                using (var pen = new Pen(BorderCol))
                    e.Graphics.DrawLine(pen, 0, 0, bottom.Width, 0);
            };

            _lblStatus = new Label
            {
                Text = "준비 완료 — 먼저 [① 기기 진단 & 준비] 또는 [③ 원클릭 롬 설치] 탭을 이용해 주세요.",
                Location = new Point(16, 8),
                Size = new Size(710, 22),
                Font = new Font("Malgun Gothic", 9.2f, FontStyle.Bold),
                ForeColor = TextMain
            };
            _btnCancel = MakeSecondaryButton("작업 중단", 86, 26);
            _btnCancel.Location = new Point(764, 5);
            _btnCancel.Enabled = false;
            _btnCancel.Click += (s, e) =>
            {
                if (_cts != null && !_cts.IsCancellationRequested)
                {
                    AppendLog("[사용자 요청] 안전하게 작업 중단을 요청했습니다...");
                    _cts.Cancel();
                }
            };
            _btnSaveLog = MakeSecondaryButton("로그 저장", 86, 26);
            _btnSaveLog.Location = new Point(858, 5);
            _btnSaveLog.Click += (s, e) => SaveLogToFile();

            _progress = new ProgressBar
            {
                Location = new Point(16, 36),
                Size = new Size(928, 14),
                Style = ProgressBarStyle.Continuous
            };

            _txtLog = new TextBox
            {
                Location = new Point(16, 56),
                Size = new Size(928, 138),
                Multiline = true,
                ReadOnly = true,
                ScrollBars = ScrollBars.Vertical,
                BackColor = Color.FromArgb(24, 28, 36),
                ForeColor = Color.FromArgb(228, 236, 245),
                Font = new Font("Consolas", 9f),
                Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right
            };

            bottom.Controls.AddRange(new Control[] { _lblStatus, _btnCancel, _btnSaveLog, _progress, _txtLog });

            // --- Center TabControl ---
            _tabs = new TabControl
            {
                Dock = DockStyle.Fill,
                Padding = new Point(14, 7),
                Font = new Font("Malgun Gothic", 9.8f, FontStyle.Bold)
            };

            _tabs.TabPages.Add(BuildTabDiagnostics());
            _tabs.TabPages.Add(BuildTabBackup());
            _tabs.TabPages.Add(BuildTabFlash());
            _tabs.TabPages.Add(BuildTabRootHelper());

            Controls.Add(_tabs);
            Controls.Add(bottom);
            Controls.Add(header);
        }

        private TabPage BuildTabDiagnostics()
        {
            var page = new TabPage("① 기기 진단 & 준비") { BackColor = BgMain, Padding = new Padding(14) };

            var cardActions = MakeCard("1. 연결 및 사전 안전 진단 (기기에 아무것도 쓰지 않음)", 14, 12, 918, 118);

            _btnDiagAdb = MakePrimaryButton("★ 기기 자동 진단 (ADB)", 210, 40);
            _btnDiagAdb.Location = new Point(18, 36);
            _btnDiagAdb.Click += async (s, e) => await RunGuardedAsync("ADB 기기 자동 진단", RunAdbDiagnosticsAsync);

            _btnCheckEdlOnly = MakeSecondaryButton("9008(EDL) 안전 검사만 실행", 210, 40);
            _btnCheckEdlOnly.Location = new Point(242, 36);
            _btnCheckEdlOnly.Click += async (s, e) => await RunGuardedAsync("EDL 사전 안전 검사", ct => RunEdlFlashAsync(true, ct));

            _btnInstallDriver = MakeSecondaryButton("Qualcomm 9008 드라이버 설치", 220, 40);
            _btnInstallDriver.Location = new Point(466, 36);
            _btnInstallDriver.Click += async (s, e) => await RunGuardedAsync("9008 드라이버 설치", InstallEdlDriverAsync);

            _btnRebootEdl = MakeSecondaryButton("ADB로 9008(EDL) 모드 진입", 200, 40);
            _btnRebootEdl.Location = new Point(700, 36);
            _btnRebootEdl.Click += async (s, e) => await RunGuardedAsync("9008 모드 진입", RebootToEdlAsync);

            var lblTip = new Label
            {
                Text = "※ USB 디버깅이 꺼져 있거나 태블릿이 켜지지 않을 때 수동 9008 진입: 전원 완전히 끄기 → 볼륨(+) + 볼륨(-) 동시에 누른 채 PC에 USB 케이블 연결",
                Location = new Point(18, 86),
                Size = new Size(884, 20),
                Font = new Font("Malgun Gothic", 8.6f),
                ForeColor = TextSub
            };
            cardActions.Controls.AddRange(new Control[] { _btnDiagAdb, _btnCheckEdlOnly, _btnInstallDriver, _btnRebootEdl, lblTip });

            var cardResult = MakeCard("2. 진단 결과 및 권장 안내", 14, 142, 918, 224);
            _txtDiagSummary = new TextBox
            {
                Location = new Point(16, 32),
                Size = new Size(884, 176),
                Multiline = true,
                ReadOnly = true,
                ScrollBars = ScrollBars.Vertical,
                BackColor = Color.FromArgb(250, 252, 255),
                Font = new Font("Malgun Gothic", 9.3f),
                Text =
                    "여기에 태블릿 진단 결과가 알기 쉽게 표시됩니다.\r\n\r\n" +
                    "• 처음 설치하시는 분 (순정 ZUI / 타 롬에서 이동):\r\n" +
                    "  1) [② 백업 & 복원] 탭에서 사진·문서·앱을 백업하세요.\r\n" +
                    "  2) 처음 쓰는 PC라면 위 [Qualcomm 9008 드라이버 설치]를 1회 실행하세요.\r\n" +
                    "  3) [③ 원클릭 롬 설치] 탭에서 기기 지역(PRC/ROW)을 고르고 [최초 설치 - 자동 초기화]로 설치하세요.\r\n\r\n" +
                    "• 주의: 설치 중 다른 ADB 프로그램(LTBox, scrcpy 등)은 모두 닫아 주세요."
            };
            cardResult.Controls.Add(_txtDiagSummary);

            page.Controls.AddRange(new Control[] { cardActions, cardResult });
            return page;
        }

        private TabPage BuildTabBackup()
        {
            var page = new TabPage("② 백업 & 복원") { BackColor = BgMain, Padding = new Padding(14) };

            var cardPath = MakeCard("1. 백업 저장 / 복원 폴더", 14, 12, 918, 78);
            var defaultBk = Path.Combine(_romDir, "BACKUPS");
            _txtBackupDir = new TextBox
            {
                Text = defaultBk,
                Location = new Point(18, 34),
                Size = new Size(760, 26),
                Font = new Font("Malgun Gothic", 9.2f)
            };
            var btnPickBk = MakeSecondaryButton("폴더 선택", 112, 28);
            btnPickBk.Location = new Point(788, 32);
            btnPickBk.Click += (s, e) =>
            {
                using (var dlg = new FolderBrowserDialog { Description = "백업 저장 또는 복원할 폴더를 선택하세요", SelectedPath = Directory.Exists(_txtBackupDir.Text) ? _txtBackupDir.Text : _romDir })
                {
                    if (dlg.ShowDialog() == DialogResult.OK)
                        _txtBackupDir.Text = dlg.SelectedPath;
                }
            };
            cardPath.Controls.AddRange(new Control[] { _txtBackupDir, btnPickBk });

            var cardOpts = MakeCard("2. 백업 항목 선택 (ADB 유선 연결 필요 · 루팅 불필요)", 14, 102, 918, 146);
            _chkBkMedia = new CheckBox { Text = "사진 · 동영상 · 음악 폴더 (DCIM, Pictures, Movies, Music)", Checked = true, Location = new Point(20, 34), Size = new Size(520, 24), Font = new Font("Malgun Gothic", 9.3f) };
            _chkBkDocs = new CheckBox { Text = "문서 · 다운로드 폴더 (Download, Documents)", Checked = true, Location = new Point(20, 62), Size = new Size(520, 24), Font = new Font("Malgun Gothic", 9.3f) };
            _chkBkApks = new CheckBox { Text = "설치된 사용자 앱 APK 파일 백업 (복원 시 자동 재설치 지원)", Checked = true, Location = new Point(20, 90), Size = new Size(520, 24), Font = new Font("Malgun Gothic", 9.3f) };
            _chkBkSettings = new CheckBox { Text = "현재 앱 목록 · 시스템 설정 참고 기록 저장 (backup_info.txt)", Checked = true, Location = new Point(20, 116), Size = new Size(520, 24), Font = new Font("Malgun Gothic", 9.3f) };

            var lblNote = new Label
            {
                Text = "※ 안내:\r\n• 안드로이드 보안 정책상 은행 앱 로그인 정보·공동인증서·메신저 대화 내용은\r\n  앱 자체 백업(삼성 스마트 스위치 / 카카오톡 백업 / 인증서 재발급 등)을\r\n  함께 사용해 주세요.\r\n• 백업 시 선택한 폴더 아래에 날짜별 폴더(TB710FU_YYYYMMDD_HHMMSS)가\r\n  자동 생성됩니다. 복원할 때는 그 날짜 폴더를 선택해 주세요.",
                Location = new Point(548, 30),
                Size = new Size(354, 108),
                Font = new Font("Malgun Gothic", 8.5f),
                ForeColor = TextSub
            };
            cardOpts.Controls.AddRange(new Control[] { _chkBkMedia, _chkBkDocs, _chkBkApks, _chkBkSettings, lblNote });

            var cardRun = MakeCard("3. 실행", 14, 260, 918, 106);
            _btnStartBackup = MakePrimaryButton("태블릿 → PC 백업 시작", 260, 46);
            _btnStartBackup.Location = new Point(18, 38);
            _btnStartBackup.Click += async (s, e) => await RunGuardedAsync("태블릿 백업", RunBackupAsync);

            _btnStartRestore = MakeSecondaryButton("PC 백업 폴더 → 태블릿 복원 시작", 280, 46);
            _btnStartRestore.Location = new Point(296, 38);
            _btnStartRestore.Click += async (s, e) => await RunGuardedAsync("태블릿 복원", RunRestoreAsync);

            cardRun.Controls.AddRange(new Control[] { _btnStartBackup, _btnStartRestore });

            page.Controls.AddRange(new Control[] { cardPath, cardOpts, cardRun });
            return page;
        }

        private TabPage BuildTabFlash()
        {
            var page = new TabPage("③ 원클릭 롬 설치 (EDL 9008)") { BackColor = BgMain, Padding = new Padding(14) };

            var cardRegion = MakeCard("1. 기기 하드웨어 지역", 14, 12, 294, 128);
            _rbPrc = new RadioButton { Text = "중국 내수판 (PRC) — 기본", Checked = true, Location = new Point(18, 38), Size = new Size(258, 26), Font = new Font("Malgun Gothic", 9.4f, FontStyle.Bold) };
            _rbRow = new RadioButton { Text = "글로벌 정발판 (ROW)", Checked = false, Location = new Point(18, 70), Size = new Size(258, 26), Font = new Font("Malgun Gothic", 9.4f) };
            var lblRegNote = new Label { Text = "※ 샤오신패드 프로 GT 11.1은 PRC 선택", Location = new Point(18, 100), Size = new Size(260, 20), Font = new Font("Malgun Gothic", 8.2f), ForeColor = TextSub };
            cardRegion.Controls.AddRange(new Control[] { _rbPrc, _rbRow, lblRegNote });

            var cardWipe = MakeCard("2. 설치 방식", 322, 12, 296, 128);
            _rbWipe = new RadioButton { Text = "최초 설치 — 자동 초기화 (WIPE)", Checked = true, Location = new Point(18, 38), Size = new Size(264, 26), Font = new Font("Malgun Gothic", 9.4f, FontStyle.Bold) };
            _rbNoWipe = new RadioButton { Text = "업그레이드 — 데이터 유지 (NO-WIPE)", Checked = false, Location = new Point(18, 70), Size = new Size(264, 26), Font = new Font("Malgun Gothic", 9.4f) };
            var lblWipeNote = new Label { Text = "※ 순정 ZUI에서 처음 설치 시 반드시 초기화!", Location = new Point(18, 100), Size = new Size(268, 20), Font = new Font("Malgun Gothic", 8.2f), ForeColor = WarnAmber };
            cardWipe.Controls.AddRange(new Control[] { _rbWipe, _rbNoWipe, lblWipeNote });

            var cardRoot = MakeCard("3. 루팅 여부 (둘 다 잠금 Green 부팅)", 632, 12, 300, 128);
            _rbNoRoot = new RadioButton { Text = "순정 (비루팅) — 일반 사용자 추천!", Checked = true, Location = new Point(18, 38), Size = new Size(270, 26), Font = new Font("Malgun Gothic", 9.4f, FontStyle.Bold) };
            _rbKsu = new RadioButton { Text = "KernelSU Next v3.4.2 루팅 포함", Checked = false, Location = new Point(18, 70), Size = new Size(270, 26), Font = new Font("Malgun Gothic", 9.4f) };
            var lblRootNote = new Label { Text = "※ 비루팅도 돌비·갤러리AI·세컨드스크린 100% 작동", Location = new Point(18, 100), Size = new Size(274, 20), Font = new Font("Malgun Gothic", 8.2f), ForeColor = SuccessGreen };
            cardRoot.Controls.AddRange(new Control[] { _rbNoRoot, _rbKsu, lblRootNote });

            var cardInfo = MakeCard("본체 영구 내장 기능 안내 (별도 모듈 설치·재설정 불필요)", 14, 152, 918, 108);
            var lblInfo = new Label
            {
                Text =
                    "• 삼성 돌비 애트모스 (4스피커 자동 회전 포함)  • 삼성 갤러리 AI (지우개/편집)  • 삼성 세컨드 스크린 (PC 무선 확장 모니터 + 터치/펜)\r\n" +
                    "• 레노버 펜 (AP602U/AP501U 커서·필기·버튼)  • 삼성 보안 폴더 (KnoxCore)  • RAM Plus(6GB) · 배터리 수명/우회 충전 · DeX 터치패드\r\n" +
                    "• 안전장치: 설치 전 SHA-256 무결성 검증 → TB710FU 기기/A슬롯/롤백 인덱스/pvmfw 일치 확인 → 기록 후 15개 파티션 전체 재검사 후 재부팅!",
                Location = new Point(18, 30),
                Size = new Size(884, 68),
                Font = new Font("Malgun Gothic", 8.9f),
                ForeColor = TextMain
            };
            cardInfo.Controls.Add(lblInfo);

            var cardExec = MakeCard("4. 설치 실행 (약 8~10분 소요 · 진행 중 절대 케이블 분리 금지!)", 14, 270, 918, 96);
            _btnVerifyFiles = MakeSecondaryButton("파일 무결성 검사 (SHA-256)", 230, 46);
            _btnVerifyFiles.Location = new Point(18, 34);
            _btnVerifyFiles.Click += async (s, e) => await RunGuardedAsync("이미지 무결성 검사", RunVerifyFilesOnlyAsync);

            _btnStartFlash = MakePrimaryButton("★ 원클릭 롬 설치 시작 (9008 EDL)", 340, 46);
            _btnStartFlash.Location = new Point(268, 34);
            _btnStartFlash.Font = new Font("Malgun Gothic", 10.5f, FontStyle.Bold);
            _btnStartFlash.Click += async (s, e) => await RunGuardedAsync("원클릭 롬 설치", ct => RunEdlFlashAsync(false, ct));

            var lblSafe = new Label
            {
                Text = "설치 시작 전 9008(EDL) 모드로 연결되어 있으면 바로 진행되고,\r\n아직 안 되어 있으면 9008 연결을 자동으로 기다립니다.",
                Location = new Point(626, 36),
                Size = new Size(280, 44),
                Font = new Font("Malgun Gothic", 8.4f),
                ForeColor = TextSub
            };
            cardExec.Controls.AddRange(new Control[] { _btnVerifyFiles, _btnStartFlash, lblSafe });

            page.Controls.AddRange(new Control[] { cardRegion, cardWipe, cardRoot, cardInfo, cardExec });
            return page;
        }

        private TabPage BuildTabRootHelper()
        {
            var page = new TabPage("④ 루트 보조 & 주의사항") { BackColor = BgMain, Padding = new Padding(14) };

            var cardOpt = MakeCard("KernelSU Next 루팅 선택자용 도우미 (순정 비루팅 사용자는 필요 없음)", 14, 12, 918, 134);
            _btnInstallKsuApk = MakePrimaryButton("KernelSU Next 관리 앱 설치 (ADB)", 260, 42);
            _btnInstallKsuApk.Location = new Point(18, 36);
            _btnInstallKsuApk.Click += async (s, e) => await RunGuardedAsync("KernelSU Next 앱 설치", InstallKsuApkAsync);

            _btnPushRootMods = MakeSecondaryButton("선택 모듈 태블릿 Download로 전송", 270, 42);
            _btnPushRootMods.Location = new Point(296, 36);
            _btnPushRootMods.Click += async (s, e) => await RunGuardedAsync("선택 모듈 전송", PushOptionalRootModulesAsync);

            _btnRebootNormal = MakeSecondaryButton("태블릿 재부팅 (ADB)", 180, 42);
            _btnRebootNormal.Location = new Point(584, 36);
            _btnRebootNormal.Click += async (s, e) => await RunGuardedAsync("기기 재부팅", RebootNormalAsync);

            var lblOptDesc = new Label
            {
                Text = "※ 전송되는 선택 모듈: ReZygisk v1.0.0, AlwaysStrong v1.0.6.1 (루팅 환경에서 구글 Play Integrity / 은행 앱 은닉이 필요할 때만 KernelSU Next 앱의 '모듈 → 설치'에서 설치하세요.)",
                Location = new Point(18, 92),
                Size = new Size(884, 32),
                Font = new Font("Malgun Gothic", 8.6f),
                ForeColor = TextSub
            };
            cardOpt.Controls.AddRange(new Control[] { _btnInstallKsuApk, _btnPushRootMods, _btnRebootNormal, lblOptDesc });

            var cardWarn = MakeCard("필수 주의사항 (부팅 보호 · 실사용 팁)", 14, 158, 918, 208);
            var lblWarn = new Label
            {
                Text =
                    "1. [절대 금지] KernelSU Next 앱 홈 화면의 '직접 설치 (Direct Install)' 버튼은 절대 누르지 마세요!\r\n" +
                    "   → 부트로더가 잠긴 상태에서 부팅 이미지가 서명 없이 덮어써져 부팅이 막힐 수 있습니다.\r\n\r\n" +
                    "2. [절대 금지] 설정의 '소프트웨어 업데이트 (One UI OS 본체 업데이트)'는 실행하지 마세요.\r\n" +
                    "   → 반대로 상단에 뜨는 '보안 정책 업데이트(악성 앱·스팸 차단 목록)'는 안심하고 업데이트해도 됩니다.\r\n\r\n" +
                    "3. [은행 앱 사용 팁] PC 연결 작업이 끝난 뒤에는 태블릿 [설정 → 개발자 옵션]에서 USB 디버깅 및 무선 디버깅을 꺼주세요.\r\n" +
                    "   → 와이파이 전용 태블릿에서는 은행 앱 본인확인(유심 자동 읽기) 대신 '공동인증서/금융인증서 가져오기'로 로그인하면 정상 작동합니다.\r\n\r\n" +
                    "4. [순정 ZUI 복구] 언제든 레노버 공식 RSA(Software Fix) 도구로 정식 순정 롬으로 되돌릴 수 있습니다.",
                Location = new Point(18, 32),
                Size = new Size(884, 166),
                Font = new Font("Malgun Gothic", 9f),
                ForeColor = TextMain
            };
            cardWarn.Controls.Add(lblWarn);

            page.Controls.AddRange(new Control[] { cardOpt, cardWarn });
            return page;
        }

        private GroupBox MakeCard(string title, int x, int y, int w, int h)
        {
            return new GroupBox
            {
                Text = "  " + title + "  ",
                Location = new Point(x, y),
                Size = new Size(w, h),
                BackColor = BgCard,
                ForeColor = TextMain,
                Font = new Font("Malgun Gothic", 9.5f, FontStyle.Bold)
            };
        }

        private Button MakePrimaryButton(string text, int w, int h)
        {
            var b = new Button
            {
                Text = text,
                Size = new Size(w, h),
                FlatStyle = FlatStyle.Flat,
                BackColor = PrimaryBlue,
                ForeColor = Color.White,
                Font = new Font("Malgun Gothic", 9.5f, FontStyle.Bold),
                Cursor = Cursors.Hand
            };
            b.FlatAppearance.BorderSize = 0;
            b.FlatAppearance.MouseOverBackColor = PrimaryHover;
            return b;
        }

        private Button MakeSecondaryButton(string text, int w, int h)
        {
            var b = new Button
            {
                Text = text,
                Size = new Size(w, h),
                FlatStyle = FlatStyle.Flat,
                BackColor = Color.FromArgb(238, 242, 249),
                ForeColor = TextMain,
                Font = new Font("Malgun Gothic", 9f, FontStyle.Bold),
                Cursor = Cursors.Hand
            };
            b.FlatAppearance.BorderColor = BorderCol;
            b.FlatAppearance.BorderSize = 1;
            return b;
        }

        private void PickRomFolder()
        {
            using (var dlg = new FolderBrowserDialog { Description = "TB710FU One UI 9 롬 폴더(rawprogram-tb710-oneui9.xml 포함)를 선택하세요", SelectedPath = _romDir })
            {
                if (dlg.ShowDialog() == DialogResult.OK)
                {
                    _romDir = dlg.SelectedPath;
                    _lblRomPath.Text = "롬 폴더: " + _romDir;
                    _txtBackupDir.Text = Path.Combine(_romDir, "BACKUPS");
                    CheckPathWarning();
                }
            }
        }

        private void CheckPathWarning()
        {
            bool hasNonAsciiOrSpace = _romDir.Any(c => c > 127 || c == ' ');
            bool hasRomXml = File.Exists(Path.Combine(_romDir, "rawprogram-tb710-oneui9.xml"));
            if (!hasRomXml)
            {
                _lblPathWarn.Text = "⚠ 현재 폴더에 rawprogram-tb710-oneui9.xml 파일이 없습니다. [폴더 변경]으로 압축을 푼 롬 폴더를 지정해 주세요.";
                _lblPathWarn.Visible = true;
            }
            else if (hasNonAsciiOrSpace)
            {
                _lblPathWarn.Text = "⚠ 경로에 한글 또는 띄어쓰기가 포함되어 있습니다! EDL 설치 오류를 막으려면 C:\\TB710FU_OneUI9 같은 짧은 영문 경로로 옮겨 주세요.";
                _lblPathWarn.Visible = true;
            }
            else
            {
                _lblPathWarn.Visible = false;
            }
        }

        private T ReadUi<T>(Func<T> getter)
        {
            if (InvokeRequired) return (T)Invoke(getter);
            return getter();
        }

        private DialogResult ShowMsg(string text, string caption, MessageBoxButtons buttons, MessageBoxIcon icon)
        {
            if (InvokeRequired) return (DialogResult)Invoke((Func<DialogResult>)(() => MessageBox.Show(this, text, caption, buttons, icon)));
            return MessageBox.Show(this, text, caption, buttons, icon);
        }

        private void AppendLog(string msg)
        {
            if (InvokeRequired) { BeginInvoke((Action)(() => AppendLog(msg))); return; }
            string line = string.Format("[{0:HH:mm:ss}] {1}", DateTime.Now, msg);
            _txtLog.AppendText(line + "\r\n");
        }

        private void SetStatus(string msg, int progressPercent = -1)
        {
            if (InvokeRequired) { BeginInvoke((Action)(() => SetStatus(msg, progressPercent))); return; }
            _lblStatus.Text = msg;
            if (progressPercent >= 0 && progressPercent <= 100)
            {
                _progress.Style = ProgressBarStyle.Continuous;
                _progress.Value = progressPercent;
            }
        }

        private void SetBusy(bool busy)
        {
            if (InvokeRequired) { BeginInvoke((Action)(() => SetBusy(busy))); return; }
            _busy = busy;
            _btnRefresh.Enabled = !busy;
            _btnPickRom.Enabled = !busy;
            _btnDiagAdb.Enabled = !busy;
            _btnCheckEdlOnly.Enabled = !busy;
            _btnInstallDriver.Enabled = !busy;
            _btnRebootEdl.Enabled = !busy;
            _btnStartBackup.Enabled = !busy;
            _btnStartRestore.Enabled = !busy;
            _btnVerifyFiles.Enabled = !busy;
            _btnStartFlash.Enabled = !busy;
            _btnInstallKsuApk.Enabled = !busy;
            _btnPushRootMods.Enabled = !busy;
            _btnRebootNormal.Enabled = !busy;
            _btnCancel.Enabled = busy;
        }

        private async Task RunGuardedAsync(string taskName, Func<CancellationToken, Task> work)
        {
            if (_busy) return;
            _cts = new CancellationTokenSource();
            SetBusy(true);
            SetStatus(taskName + " 진행 중...", 0);
            AppendLog("============================================================");
            AppendLog("시작: " + taskName);
            try
            {
                await Task.Run(() => work(_cts.Token), _cts.Token);
                SetStatus(taskName + " 완료!", 100);
                AppendLog("완료: " + taskName);
            }
            catch (OperationCanceledException)
            {
                SetStatus(taskName + " 중단됨", 0);
                AppendLog("[중단] 사용자가 작업을 중단했습니다.");
            }
            catch (Exception ex)
            {
                SetStatus("오류: " + ex.Message, 0);
                AppendLog("[오류] " + ex.Message);
                ShowMsg(ex.Message, taskName + " 실패", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            finally
            {
                SetBusy(false);
                _cts.Dispose();
                _cts = null;
            }
            await RefreshConnectionStatusAsync();
        }

        private void SaveLogToFile()
        {
            using (var dlg = new SaveFileDialog { Filter = "텍스트 파일 (*.txt)|*.txt", FileName = "TB710FU_Tool_Log_" + DateTime.Now.ToString("yyyyMMdd_HHmmss") + ".txt" })
            {
                if (dlg.ShowDialog() == DialogResult.OK)
                {
                    File.WriteAllText(dlg.FileName, _txtLog.Text, Encoding.UTF8);
                    MessageBox.Show("로그를 저장했습니다:\n" + dlg.FileName, "저장 완료", MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
            }
        }

        // =====================================================================
        // External tool runners (ADB & EDL)
        // =====================================================================
        private string GetAdbExe()
        {
            string bundled = Path.Combine(_romDir, "tools", "adb", "adb.exe");
            if (File.Exists(bundled)) return bundled;
            string local = Path.Combine(_baseDir, "tools", "adb", "adb.exe");
            if (File.Exists(local)) return local;
            return "adb.exe";
        }

        private Tuple<int, string> RunProcess(string exe, string args, string workDir, CancellationToken ct, Action<string> onLine = null)
        {
            var psi = new ProcessStartInfo
            {
                FileName = exe,
                Arguments = args,
                WorkingDirectory = string.IsNullOrEmpty(workDir) ? _romDir : workDir,
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                CreateNoWindow = true,
                StandardOutputEncoding = Encoding.UTF8,
                StandardErrorEncoding = Encoding.UTF8
            };
            // Keep ADB temp/home inside tool work folder to avoid Korean username path issues
            string adbTmp = Path.Combine(_romDir, "work", "adb_tmp");
            try { Directory.CreateDirectory(adbTmp); } catch { adbTmp = Path.GetTempPath(); }
            psi.EnvironmentVariables["TEMP"] = adbTmp;
            psi.EnvironmentVariables["TMP"] = adbTmp;
            psi.EnvironmentVariables["ANDROID_USER_HOME"] = adbTmp;
            psi.EnvironmentVariables["HOME"] = adbTmp;

            var sb = new StringBuilder();
            using (var proc = new Process { StartInfo = psi })
            {
                proc.OutputDataReceived += (s, e) =>
                {
                    if (e.Data != null)
                    {
                        lock (sb) sb.AppendLine(e.Data);
                        if (onLine != null) onLine(e.Data);
                    }
                };
                proc.ErrorDataReceived += (s, e) =>
                {
                    if (e.Data != null)
                    {
                        lock (sb) sb.AppendLine(e.Data);
                        if (onLine != null) onLine(e.Data);
                    }
                };
                proc.Start();
                proc.BeginOutputReadLine();
                proc.BeginErrorReadLine();
                while (!proc.WaitForExit(150))
                {
                    if (ct.IsCancellationRequested)
                    {
                        try { proc.Kill(); } catch { }
                        ct.ThrowIfCancellationRequested();
                    }
                }
                proc.WaitForExit();
                return Tuple.Create(proc.ExitCode, sb.ToString());
            }
        }

        private string FindEdlComPort(out bool raw9008Present)
        {
            raw9008Present = false;
            try
            {
                using (var searcher = new ManagementObjectSearcher("SELECT Name, DeviceID FROM Win32_PnPEntity WHERE DeviceID LIKE '%VID_05C6&PID_9008%'"))
                {
                    foreach (ManagementObject obj in searcher.Get())
                    {
                        raw9008Present = true;
                        string name = (obj["Name"] ?? "").ToString();
                        var m = Regex.Match(name, @"\((COM\d+)\)");
                        if (m.Success) return m.Groups[1].Value;
                    }
                }
            }
            catch { }
            return null;
        }

        private string GetFirstAdbDevice(CancellationToken ct)
        {
            try
            {
                var r = RunProcess(GetAdbExe(), "devices", _romDir, ct);
                foreach (var line in r.Item2.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries))
                {
                    if (line.StartsWith("List of devices") || line.StartsWith("*")) continue;
                    var parts = line.Split(new[] { '\t', ' ' }, StringSplitOptions.RemoveEmptyEntries);
                    if (parts.Length >= 2 && parts[1] == "device") return parts[0];
                }
            }
            catch { }
            return null;
        }

        private async Task RefreshConnectionStatusAsync()
        {
            string adbDev = null;
            string edlPort = null;
            bool raw9008 = false;

            await Task.Run(() =>
            {
                edlPort = FindEdlComPort(out raw9008);
                adbDev = GetFirstAdbDevice(CancellationToken.None);
            });

            if (adbDev != null)
            {
                _lblAdbStatus.Text = "ADB: 연결됨 (" + adbDev + ")";
                _lblAdbStatus.ForeColor = SuccessGreen;
            }
            else
            {
                _lblAdbStatus.Text = "ADB: 미연결";
                _lblAdbStatus.ForeColor = TextSub;
            }

            if (edlPort != null)
            {
                _lblEdlStatus.Text = "9008(EDL): 연결됨 (" + edlPort + ")";
                _lblEdlStatus.ForeColor = SuccessGreen;
            }
            else if (raw9008)
            {
                _lblEdlStatus.Text = "9008(EDL): 드라이버 필요!";
                _lblEdlStatus.ForeColor = WarnAmber;
            }
            else
            {
                _lblEdlStatus.Text = "9008(EDL): 미연결";
                _lblEdlStatus.ForeColor = TextSub;
            }
        }

        // =====================================================================
        // Tab 1: Diagnostics, Driver, EDL Reboot
        // =====================================================================
        private string AdbShell(string cmd, CancellationToken ct)
        {
            return RunProcess(GetAdbExe(), "shell \"" + cmd + "\"", _romDir, ct).Item2.Trim();
        }

        private async Task RunAdbDiagnosticsAsync(CancellationToken ct)
        {
            string dev = GetFirstAdbDevice(ct);
            if (dev == null)
                throw new Exception("ADB로 연결된 태블릿이 없습니다.\nUSB 케이블을 연결하고 태블릿에서 'USB 디버깅'을 허용해 주세요.");

            AppendLog("ADB 기기 감지: " + dev);
            SetStatus("기기 정보 수집 중...", 35);

            string model = AdbShell("getprop ro.product.model", ct);
            string device = AdbShell("getprop ro.product.device", ct);
            string prodName = AdbShell("getprop ro.product.name", ct);
            string vndDevice = AdbShell("getprop ro.product.vendor.device", ct);
            string vndModel = AdbShell("getprop ro.product.vendor.model", ct);
            string androidVer = AdbShell("getprop ro.build.version.release", ct);
            string secPatch = AdbShell("getprop ro.build.version.security_patch", ct);
            string slot = AdbShell("getprop ro.boot.slot_suffix", ct);
            string locked = AdbShell("getprop ro.boot.flash.locked", ct);
            string vboot = AdbShell("getprop ro.boot.verifiedbootstate", ct);
            string oneui = AdbShell("getprop ro.build.version.oneui", ct);
            string regionCode = AdbShell("getprop ro.boot.countrycode", ct);
            string battRaw = AdbShell("dumpsys battery | grep level", ct);
            string batt = Regex.Match(battRaw, @"level:\s*(\d+)").Groups[1].Value;

            bool isTb710 = (vndDevice + " " + vndModel + " " + model + " " + device).ToUpperInvariant().Contains("TB710")
                           || (device == "gts9wifi" && vndDevice.ToUpperInvariant().Contains("TB710"));
            bool isOneUi = !string.IsNullOrEmpty(oneui);
            bool isSlotA = string.IsNullOrEmpty(slot) || slot == "_a";

            var sb = new StringBuilder();
            sb.AppendLine("━━━ 태블릿 자동 진단 결과 ━━━");
            sb.AppendLine(string.Format("• 연결 기기 시리얼   : {0}", dev));
            sb.AppendLine(string.Format("• 하드웨어(Vendor)   : {0} / {1}  {2}", vndModel, vndDevice, isTb710 ? "[TB710FU 정상 일치]" : "[주의: 모델 재확인 필요]"));
            sb.AppendLine(string.Format("• 현재 시스템        : {0} (Android {1}, 보안패치 {2})", isOneUi ? "삼성 One UI (버전코드 " + oneui + ")" : model + " / " + prodName, androidVer, secPatch));
            sb.AppendLine(string.Format("• 활성 슬롯          : {0}  {1}", string.IsNullOrEmpty(slot) ? "(단일)" : slot, isSlotA ? "[A 슬롯 정상]" : "[⚠ B 슬롯! 설치 전 A 슬롯 복구 필요]"));
            sb.AppendLine(string.Format("• 부트로더 / 보안    : locked={0}, verifiedboot={1}", locked, vboot));
            sb.AppendLine(string.Format("• 배터리 잔량        : {0}%  {1}", string.IsNullOrEmpty(batt) ? "확인불가" : batt, (!string.IsNullOrEmpty(batt) && int.Parse(batt) < 50) ? "[⚠ 50% 이상 충전 후 설치 권장!]" : "[안전]"));
            if (!string.IsNullOrEmpty(regionCode))
                sb.AppendLine(string.Format("• 기기 지역 코드     : {0}", regionCode));
            sb.AppendLine();
            sb.AppendLine("━━━ 권장 설치 설정 ━━━");
            if (isOneUi)
                sb.AppendLine("• 이미 One UI 9 환경입니다 → [③ 원클릭 롬 설치]에서 '데이터 유지 (NO-WIPE)' 업그레이드 또는 '자동 초기화 (WIPE)' 모두 가능합니다.");
            else
                sb.AppendLine("• 순정 ZUI / 타 롬 환경입니다 → [③ 원클릭 롬 설치]에서 반드시 '최초 설치 — 자동 초기화 (WIPE)'를 선택해 주세요!");

            string summary = sb.ToString();
            Invoke((Action)(() =>
            {
                _txtDiagSummary.Text = summary;
                if (isOneUi) _rbNoWipe.Checked = true;
                else _rbWipe.Checked = true;
            }));
            AppendLog(summary);
            await Task.FromResult(0);
        }

        private async Task InstallEdlDriverAsync(CancellationToken ct)
        {
            string inf = Path.Combine(_romDir, "tools", "driver", "Lenovo_ser.inf");
            if (!File.Exists(inf))
                throw new Exception("9008 드라이버 파일이 없습니다:\n" + inf);

            AppendLog("Qualcomm 9008 USB 드라이버 설치 요청 (관리자 권한 창에서 '예'를 눌러주세요)...");
            SetStatus("관리자 권한 승인 대기 중...", 40);
            var psi = new ProcessStartInfo
            {
                FileName = "pnputil.exe",
                Arguments = "/add-driver \"" + inf + "\" /install",
                Verb = "runas",
                UseShellExecute = true,
                WindowStyle = ProcessWindowStyle.Hidden
            };
            using (var p = Process.Start(psi))
            {
                p.WaitForExit();
                if (p.ExitCode != 0 && p.ExitCode != 3010)
                    throw new Exception("드라이버 설치 실패 (pnputil 종료코드: " + p.ExitCode + ")");
            }
            AppendLog("9008 드라이버 설치 완료!");
            ShowMsg("Qualcomm 9008 드라이버 설치가 완료되었습니다.", "드라이버 설치 완료", MessageBoxButtons.OK, MessageBoxIcon.Information);
            await Task.FromResult(0);
        }

        private async Task RebootToEdlAsync(CancellationToken ct)
        {
            string dev = GetFirstAdbDevice(ct);
            if (dev == null)
                throw new Exception("ADB 연결된 태블릿이 없습니다. USB 디버깅을 켜거나 수동 버튼으로 9008 모드에 진입해 주세요.");
            AppendLog("adb reboot edl 명령 전송 중...");
            var r = RunProcess(GetAdbExe(), "reboot edl", _romDir, ct);
            if (r.Item1 != 0)
                throw new Exception("9008 모드 진입 명령 실패: " + r.Item2);
            AppendLog("태블릿이 9008(EDL) 모드로 재부팅됩니다 (화면이 꺼진 검은 화면 상태가 정상입니다). 3초 후 포트를 확인합니다...");
            await Task.Delay(3500, ct);
        }

        // =====================================================================
        // Tab 2: Backup & Restore
        // =====================================================================
        private async Task RunBackupAsync(CancellationToken ct)
        {
            string dev = GetFirstAdbDevice(ct);
            if (dev == null)
                throw new Exception("백업을 진행하려면 태블릿을 USB 디버깅(ADB) 상태로 연결해 주세요.");

            string rootDir = ReadUi(() => _txtBackupDir.Text.Trim());
            bool bkMedia = ReadUi(() => _chkBkMedia.Checked);
            bool bkDocs = ReadUi(() => _chkBkDocs.Checked);
            bool bkApks = ReadUi(() => _chkBkApks.Checked);
            bool bkSettings = ReadUi(() => _chkBkSettings.Checked);
            if (string.IsNullOrEmpty(rootDir)) rootDir = Path.Combine(_romDir, "BACKUPS");
            string dstDir = Path.Combine(rootDir, "TB710FU_" + DateTime.Now.ToString("yyyyMMdd_HHmmss"));
            Directory.CreateDirectory(dstDir);
            AppendLog("백업 저장 폴더: " + dstDir);

            var sdFolders = new List<string>();
            if (bkMedia) sdFolders.AddRange(new[] { "DCIM", "Pictures", "Movies", "Music" });
            if (bkDocs) sdFolders.AddRange(new[] { "Download", "Documents" });

            int totalSteps = sdFolders.Count + (bkApks ? 1 : 0) + (bkSettings ? 1 : 0);
            int curStep = 0;

            foreach (var folder in sdFolders)
            {
                ct.ThrowIfCancellationRequested();
                curStep++;
                SetStatus(string.Format("저장소 백업 중 ({0}/{1}): /sdcard/{2}", curStep, Math.Max(1, totalSteps), folder), curStep * 90 / Math.Max(1, totalSteps));
                var chk = RunProcess(GetAdbExe(), "shell \"[ -d /sdcard/" + folder + " ] && echo OK\"", _romDir, ct);
                if (!chk.Item2.Contains("OK"))
                {
                    AppendLog("  건너뜀 (폴더 없음): /sdcard/" + folder);
                    continue;
                }
                string outSub = Path.Combine(dstDir, "sdcard");
                Directory.CreateDirectory(outSub);
                AppendLog("  복사 중: /sdcard/" + folder + " -> " + outSub);
                var r = RunProcess(GetAdbExe(), string.Format("pull \"/sdcard/{0}\" \"{1}\"", folder, outSub), _romDir, ct);
                AppendLog("  완료: /sdcard/" + folder + " (rc=" + r.Item1 + ")");
            }

            if (bkApks)
            {
                curStep++;
                SetStatus("사용자 앱 APK 백업 중...", curStep * 90 / Math.Max(1, totalSteps));
                string apkDir = Path.Combine(dstDir, "apks");
                Directory.CreateDirectory(apkDir);
                var pkgs = RunProcess(GetAdbExe(), "shell \"pm list packages -3 -f\"", _romDir, ct).Item2;
                int okCnt = 0;
                foreach (var rawLine in pkgs.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries))
                {
                    ct.ThrowIfCancellationRequested();
                    var m = Regex.Match(rawLine.Trim(), @"^package:(.+)=([^=]+)$");
                    if (!m.Success) continue;
                    string apkPath = m.Groups[1].Value.Trim();
                    string pkgName = m.Groups[2].Value.Trim();
                    if (!apkPath.EndsWith(".apk", StringComparison.OrdinalIgnoreCase)) continue;
                    string dstApk = Path.Combine(apkDir, pkgName + ".apk");
                    var pr = RunProcess(GetAdbExe(), string.Format("pull \"{0}\" \"{1}\"", apkPath, dstApk), _romDir, ct);
                    if (pr.Item1 == 0 && File.Exists(dstApk)) { okCnt++; AppendLog("  APK 백업: " + pkgName); }
                }
                AppendLog(string.Format("사용자 앱 APK 총 {0}개 백업 완료.", okCnt));
            }

            if (bkSettings)
            {
                curStep++;
                SetStatus("설정 요약 기록 저장 중...", 95);
                var info = new StringBuilder();
                info.AppendLine("TB710FU Backup Summary - " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
                info.AppendLine("=== Installed 3rd-party packages ===");
                info.AppendLine(RunProcess(GetAdbExe(), "shell \"pm list packages -3\"", _romDir, ct).Item2);
                info.AppendLine("=== System settings ===");
                info.AppendLine(RunProcess(GetAdbExe(), "shell \"settings list system\"", _romDir, ct).Item2);
                File.WriteAllText(Path.Combine(dstDir, "backup_info.txt"), info.ToString(), Encoding.UTF8);
            }

            AppendLog("백업 완료! 위치: " + dstDir);
            ShowMsg("백업이 완료되었습니다!\n\n저장 위치:\n" + dstDir, "백업 완료", MessageBoxButtons.OK, MessageBoxIcon.Information);
            await Task.FromResult(0);
        }

        private async Task RunRestoreAsync(CancellationToken ct)
        {
            string dev = GetFirstAdbDevice(ct);
            if (dev == null)
                throw new Exception("복원을 진행하려면 태블릿을 USB 디버깅(ADB) 상태로 연결해 주세요.");

            string srcDir = ReadUi(() => _txtBackupDir.Text.Trim());
            if (!Directory.Exists(srcDir))
                throw new Exception("선택한 백업 폴더가 존재하지 않습니다:\n" + srcDir);

            string sdSrc = Path.Combine(srcDir, "sdcard");
            string apkSrc = Path.Combine(srcDir, "apks");
            if (!Directory.Exists(sdSrc) && !Directory.Exists(apkSrc))
                throw new Exception("선택한 폴더 안에 'sdcard' 또는 'apks' 백업 폴더가 없습니다.\n날짜별 백업 폴더(TB710FU_YYYYMMDD_HHMMSS)를 직접 선택해 주세요.");

            var ask = ShowMsg("아래 백업 폴더의 파일과 앱을 태블릿으로 복원할까요?\n\n" + srcDir, "복원 확인", MessageBoxButtons.YesNo, MessageBoxIcon.Question);
            if (ask != DialogResult.Yes) return;

            if (Directory.Exists(sdSrc))
            {
                var dirs = Directory.GetDirectories(sdSrc);
                for (int i = 0; i < dirs.Length; i++)
                {
                    ct.ThrowIfCancellationRequested();
                    string name = Path.GetFileName(dirs[i]);
                    SetStatus(string.Format("저장소 복원 중 ({0}/{1}): {2}", i + 1, dirs.Length, name), (i + 1) * 50 / Math.Max(1, dirs.Length));
                    AppendLog("  복원 중: " + name + " -> /sdcard/");
                    var r = RunProcess(GetAdbExe(), string.Format("push \"{0}\" \"/sdcard/\"", dirs[i]), _romDir, ct);
                    AppendLog("  완료: " + name + " (rc=" + r.Item1 + ")");
                }
            }

            if (Directory.Exists(apkSrc))
            {
                var apks = Directory.GetFiles(apkSrc, "*.apk");
                int okCnt = 0;
                for (int i = 0; i < apks.Length; i++)
                {
                    ct.ThrowIfCancellationRequested();
                    string fn = Path.GetFileName(apks[i]);
                    SetStatus(string.Format("앱 설치 중 ({0}/{1}): {2}", i + 1, apks.Length, fn), 50 + (i + 1) * 48 / Math.Max(1, apks.Length));
                    var r = RunProcess(GetAdbExe(), string.Format("install -r \"{0}\"", apks[i]), _romDir, ct);
                    if (r.Item1 == 0 && r.Item2.Contains("Success")) { okCnt++; AppendLog("  앱 복원 성공: " + fn); }
                    else AppendLog("  앱 복원 건너뜀(분할 APK 등): " + fn);
                }
                AppendLog(string.Format("APK 복원 완료: {0}/{1}개 성공", okCnt, apks.Length));
            }

            ShowMsg("백업 복원이 완료되었습니다!", "복원 완료", MessageBoxButtons.OK, MessageBoxIcon.Information);
            await Task.FromResult(0);
        }

        // =====================================================================
        // Tab 3: SHA-256 Verify + Safe EDL 9008 Flasher (100% parity with install.ps1)
        // =====================================================================
        private Dictionary<string, string> LoadSha256Sums()
        {
            string sumFile = Path.Combine(_romDir, "SHA256SUMS.txt");
            if (!File.Exists(sumFile))
                throw new Exception("SHA256SUMS.txt 파일이 없습니다:\n" + sumFile);

            var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var line in File.ReadAllLines(sumFile))
            {
                var m = Regex.Match(line.Trim(), @"^([0-9a-fA-F]{64})\s+\*?(.+)$");
                if (m.Success) map[m.Groups[2].Value.Trim().Replace('\\', '/')] = m.Groups[1].Value.ToUpperInvariant();
            }
            return map;
        }

        private string ComputeSha256(string path, CancellationToken ct)
        {
            using (var sha = SHA256.Create())
            using (var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 1024 * 1024))
            {
                byte[] buf = new byte[1024 * 1024];
                int read;
                while ((read = fs.Read(buf, 0, buf.Length)) > 0)
                {
                    ct.ThrowIfCancellationRequested();
                    sha.TransformBlock(buf, 0, read, null, 0);
                }
                sha.TransformFinalBlock(new byte[0], 0, 0);
                return BitConverter.ToString(sha.Hash).Replace("-", "").ToUpperInvariant();
            }
        }

        private List<ProgramItem> PrepareBootVariantAndPlan(string region, bool useKsu, Dictionary<string, string> sums, out string planXmlPath, CancellationToken ct)
        {
            string imagesDir = Path.Combine(_romDir, "images");
            string workDir = Path.Combine(_romDir, "work");
            Directory.CreateDirectory(workDir);

            // Stage selected boot variant (images_noroot vs images_ksu) cleanly into images/
            string bootVariantFolder = useKsu ? "images_ksu" : "images_noroot";
            string bootVariantDir = Path.Combine(_romDir, bootVariantFolder);
            if (Directory.Exists(bootVariantDir))
            {
                AppendLog(string.Format("부팅 모드 준비: {0} ({1})", useKsu ? "KernelSU Next v3.4.2 루팅 포함" : "순정 비루팅", bootVariantFolder));
                foreach (var bf in new[] { "init_boot_a.img", "vbmeta_a.img", "vbmeta_a-prc.img" })
                {
                    string src = Path.Combine(bootVariantDir, bf);
                    string dst = Path.Combine(imagesDir, bf);
                    if (!File.Exists(src))
                        throw new Exception("부팅 변형 파일이 없습니다: " + src);
                    File.Copy(src, dst, true);
                    // Override expected hash for this filename from bootVariantFolder entry in SHA256SUMS.txt
                    string key = bootVariantFolder + "/" + bf;
                    if (sums.ContainsKey(key))
                        sums[bf] = sums[key];
                }
            }
            else if (useKsu)
            {
                throw new Exception("images_ksu 폴더가 없습니다. 배포 패키지가 완전한지 확인해 주세요.");
            }

            string origXml = Path.Combine(_romDir, "rawprogram-tb710-oneui9.xml");
            if (!File.Exists(origXml))
                throw new Exception("rawprogram-tb710-oneui9.xml 파일이 없습니다.");

            var doc = new XmlDocument();
            doc.Load(origXml);
            var nodes = doc.SelectNodes("//program");
            var items = new List<ProgramItem>();
            int swapped = 0;

            foreach (XmlNode node in nodes)
            {
                var fnAttr = node.Attributes["filename"];
                string fn = fnAttr.Value;
                if (region == "PRC")
                {
                    if (fn == "vendor_boot_a.img") { fn = "vendor_boot_a-prc.img"; fnAttr.Value = fn; swapped++; }
                    else if (fn == "vbmeta_a.img") { fn = "vbmeta_a-prc.img"; fnAttr.Value = fn; swapped++; }
                }
                items.Add(new ProgramItem
                {
                    Filename = fn,
                    NumSectors = long.Parse(node.Attributes["num_partition_sectors"].Value),
                    Lun = int.Parse(node.Attributes["physical_partition_number"].Value),
                    StartSector = long.Parse(node.Attributes["start_sector"].Value)
                });
            }

            if (region == "PRC" && swapped != 2)
                throw new Exception("rawprogram XML에서 PRC 부팅 파일 치환에 실패했습니다.");

            planXmlPath = Path.Combine(workDir, string.Format("rawprogram-{0}-{1}.xml", region.ToLowerInvariant(), useKsu ? "ksu" : "noroot"));
            File.WriteAllText(planXmlPath, doc.OuterXml.Replace("><", ">\n<") + "\n", new UTF8Encoding(false));
            return items;
        }

        private void VerifyAllFiles(List<ProgramItem> items, Dictionary<string, string> sums, CancellationToken ct, int basePct, int spanPct)
        {
            string edlDir = Path.Combine(_romDir, "tools", "edl");
            string imagesDir = Path.Combine(_romDir, "images");

            foreach (var tool in new[] { "fh_loader.exe", "QSaharaServer.exe", "xbl_s_devprg_ns.melf" })
            {
                string p = Path.Combine(edlDir, tool);
                if (!File.Exists(p)) throw new Exception("EDL 도구가 없습니다: " + p);
                string h = ComputeSha256(p, ct);
                if (!sums.ContainsKey("tools/edl/" + tool) || h != sums["tools/edl/" + tool])
                    throw new Exception("EDL 도구 손상(SHA-256 불일치): tools\\edl\\" + tool);
            }
            AppendLog("  OK  EDL 도구 3종 무결성 통과");

            for (int i = 0; i < items.Count; i++)
            {
                ct.ThrowIfCancellationRequested();
                var it = items[i];
                string f = Path.Combine(imagesDir, it.Filename);
                if (!File.Exists(f)) throw new Exception("이미지 파일 없음: " + it.Filename);
                long len = new FileInfo(f).Length;
                if (len != it.NumSectors * 4096L)
                    throw new Exception(string.Format("파일 크기 불일치: {0} (실제 {1}, 예상 {2})", it.Filename, len, it.NumSectors * 4096L));
                SetStatus(string.Format("이미지 무결성 확인 중 ({0}/{1}): {2}", i + 1, items.Count, it.Filename), basePct + (i + 1) * spanPct / items.Count);
                string h = ComputeSha256(f, ct);
                if (!sums.ContainsKey(it.Filename) || h != sums[it.Filename])
                    throw new Exception("파일 손상(SHA-256 불일치): " + it.Filename);
                AppendLog("  OK  " + it.Filename);
            }
        }

        private async Task RunVerifyFilesOnlyAsync(CancellationToken ct)
        {
            string region = ReadUi(() => _rbPrc.Checked ? "PRC" : "ROW");
            bool useKsu = ReadUi(() => _rbKsu.Checked);
            var sums = LoadSha256Sums();
            string planXml;
            var items = PrepareBootVariantAndPlan(region, useKsu, sums, out planXml, ct);
            VerifyAllFiles(items, sums, ct, 0, 98);
            ShowMsg(string.Format("모든 이미지 파일과 EDL 도구의 무결성(SHA-256)이 100% 정상입니다!\n(선택 옵션: {0} / {1})", region, useKsu ? "KernelSU 루팅" : "순정 비루팅"),
                "무결성 검사 통과", MessageBoxButtons.OK, MessageBoxIcon.Information);
            await Task.FromResult(0);
        }

        private Dictionary<string, GptEntry> ParseGpt(string file)
        {
            byte[] b = File.ReadAllBytes(file);
            if (b.Length < 4096 + 92 || Encoding.ASCII.GetString(b, 4096, 8) != "EFI PART")
                throw new Exception("파티션 표(GPT)를 읽지 못했습니다: " + file);
            long entLba = BitConverter.ToInt64(b, 4096 + 72);
            uint n = BitConverter.ToUInt32(b, 4096 + 80);
            uint sz = BitConverter.ToUInt32(b, 4096 + 84);
            var map = new Dictionary<string, GptEntry>();
            for (int i = 0; i < n; i++)
            {
                int o = (int)(entLba * 4096 + i * sz);
                if (o + 128 > b.Length) break;
                long first = BitConverter.ToInt64(b, o + 32);
                if (first == 0) continue;
                string name = Encoding.Unicode.GetString(b, o + 56, 72).TrimEnd('\0');
                map[name] = new GptEntry
                {
                    First = first,
                    Last = BitConverter.ToInt64(b, o + 40),
                    Attr = BitConverter.ToUInt64(b, o + 48)
                };
            }
            return map;
        }

        private ulong ReadAvbRollbackIndex(string file)
        {
            byte[] b = File.ReadAllBytes(file);
            if (b.Length < 128 || Encoding.ASCII.GetString(b, 0, 4) != "AVB0") return 0;
            byte[] slice = new byte[8];
            Array.Copy(b, 112, slice, 0, 8);
            Array.Reverse(slice);
            return BitConverter.ToUInt64(slice, 0);
        }

        private async Task RunEdlFlashAsync(bool checkOnly, CancellationToken ct)
        {
            string region = ReadUi(() => _rbPrc.Checked ? "PRC" : "ROW");
            bool noWipe = ReadUi(() => _rbNoWipe.Checked);
            bool useKsu = ReadUi(() => _rbKsu.Checked);

            if (!checkOnly)
            {
                string warn = string.Format(
                    "아래 설정으로 TB710FU One UI 9.0 롬을 설치합니다.\n\n" +
                    "• 하드웨어 지역 : {0}\n" +
                    "• 설치 방식     : {1}\n" +
                    "• 루팅 여부     : {2}\n\n" +
                    "{3}계속 진행할까요? (진행 중 절대 케이블을 뽑지 마세요!)",
                    region == "PRC" ? "중국 내수판 (PRC)" : "글로벌 정발판 (ROW)",
                    noWipe ? "데이터 유지 업그레이드 (NO-WIPE)" : "최초 설치 — 자동 초기화 (WIPE, 모든 데이터 삭제!)",
                    useKsu ? "KernelSU Next v3.4.2 루팅 포함" : "순정 (비루팅)",
                    noWipe ? "" : "⚠ 주의: 초기화 모드에서는 태블릿의 모든 데이터가 삭제됩니다!\n\n");
                if (ShowMsg(warn, "롬 설치 최종 확인", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes)
                    return;
            }

            string imagesDir = Path.Combine(_romDir, "images");
            string workDir = Path.Combine(_romDir, "work");
            string edlDir = Path.Combine(_romDir, "tools", "edl");
            string fh = Path.Combine(edlDir, "fh_loader.exe");
            string sahara = Path.Combine(edlDir, "QSaharaServer.exe");
            string loader = Path.Combine(edlDir, "xbl_s_devprg_ns.melf");

            var sums = LoadSha256Sums();
            string planXml;
            var items = PrepareBootVariantAndPlan(region, useKsu, sums, out planXml, ct);

            // 1. SHA-256 verification
            AppendLog("1단계: 이미지 및 EDL 도구 무결성 검사 (1~2분 소요)...");
            VerifyAllFiles(items, sums, ct, 0, checkOnly ? 55 : 25);

            // 2. Wait for 9008 EDL COM port
            AppendLog("2단계: 9008(EDL) 기기 연결 확인 중...");
            SetStatus("태블릿을 9008(EDL) 모드로 연결하세요. 기다리는 중...", checkOnly ? 60 : 28);
            string port = null;
            bool driverPrompted = false;
            for (int k = 0; k < 150 && port == null; k++)
            {
                ct.ThrowIfCancellationRequested();
                bool raw9008;
                port = FindEdlComPort(out raw9008);
                if (port != null) break;
                if (raw9008 && !driverPrompted)
                {
                    driverPrompted = true;
                    AppendLog("9008 장치는 감지되었으나 COM 포트 드라이버가 없습니다. 드라이버를 자동 설치합니다...");
                    await InstallEdlDriverAsync(ct);
                    continue;
                }
                await Task.Delay(2000, ct);
            }
            if (port == null)
                throw new Exception("9008(EDL) 장치가 COM 포트로 인식되지 않았습니다.\n케이블 연결과 9008 드라이버를 확인한 뒤 다시 시도해 주세요.");

            string comArg = "\\\\.\\" + port;
            AppendLog("9008 포트 연결됨: " + port);

            // 3. Sahara firehose loader
            SetStatus("3단계: Firehose 로더 전송 중...", checkOnly ? 70 : 32);
            var sr = RunProcess(sahara, string.Format("-p {0} -s \"13:{1}\"", comArg, loader), imagesDir, ct);
            if (!sr.Item2.Contains("Sahara protocol completed"))
            {
                string pingXml = WriteEdlXml(workDir, "ping.xml", "  <getsha256digest SECTOR_SIZE_IN_BYTES=\"4096\" num_partition_sectors=\"1\" physical_partition_number=\"0\" start_sector=\"9096\" />");
                try { SendEdlXml(fh, comArg, imagesDir, workDir, pingXml, ct); AppendLog("로더가 이미 실행 중입니다. 계속 진행합니다."); }
                catch { throw new Exception("Sahara(로더 전송) 실패.\n태블릿 전원을 완전히 끄고 다시 9008 모드로 진입한 뒤 시도해 주세요."); }
            }
            else
            {
                AppendLog("Sahara 로더 전송 완료.");
            }

            // 4. GPT, Slot A, Rollback Index, pvmfw_a safety check
            SetStatus("4단계: 기기 파티션 표 · A슬롯 · 롤백 · pvmfw 안전 검사 중...", checkOnly ? 85 : 38);
            string gpt0Path = Path.Combine(imagesDir, "gpt-lun0.bin");
            string gpt4Path = Path.Combine(imagesDir, "gpt-lun4.bin");
            string devVbPath = Path.Combine(imagesDir, "dev-vbmeta-sys.bin");
            string devPvmfwPath = Path.Combine(imagesDir, "dev-pvmfw.bin");
            foreach (var p in new[] { gpt0Path, gpt4Path, devVbPath, devPvmfwPath })
                if (File.Exists(p)) File.Delete(p);

            string readChk = WriteEdlXml(workDir, "read-check.xml",
                "  <read SECTOR_SIZE_IN_BYTES=\"4096\" file_sector_offset=\"0\" filename=\"gpt-lun0.bin\" num_partition_sectors=\"8\" physical_partition_number=\"0\" start_sector=\"0\" />",
                "  <read SECTOR_SIZE_IN_BYTES=\"4096\" file_sector_offset=\"0\" filename=\"gpt-lun4.bin\" num_partition_sectors=\"8\" physical_partition_number=\"4\" start_sector=\"0\" />",
                "  <read SECTOR_SIZE_IN_BYTES=\"4096\" file_sector_offset=\"0\" filename=\"dev-vbmeta-sys.bin\" num_partition_sectors=\"1\" physical_partition_number=\"0\" start_sector=\"4990344\" />");
            SendEdlXml(fh, comArg, imagesDir, workDir, readChk, ct, true);

            var g0 = ParseGpt(gpt0Path);
            var g4 = ParseGpt(gpt4Path);
            ulong devRI = ReadAvbRollbackIndex(devVbPath);
            ulong romRI = ReadAvbRollbackIndex(Path.Combine(imagesDir, "vbmeta_system_a.img"));
            foreach (var p in new[] { gpt0Path, gpt4Path, devVbPath })
                if (File.Exists(p)) File.Delete(p);

            var expected = new[]
            {
                Tuple.Create(0, "super", 9608L, 4990343L),
                Tuple.Create(0, "misc", 9096L, 9351L),
                Tuple.Create(0, "vbmeta_system_a", 4990344L, 4990359L),
                Tuple.Create(4, "boot_a", 112006L, 136581L),
                Tuple.Create(4, "vbmeta_a", 136634L, 136649L),
                Tuple.Create(4, "dtbo_a", 136650L, 142793L),
                Tuple.Create(4, "vendor_boot_a", 281670L, 306245L),
                Tuple.Create(4, "recovery_a", 313990L, 339589L),
                Tuple.Create(4, "init_boot_a", 340102L, 342149L)
            };
            foreach (var ex in expected)
            {
                var tbl = ex.Item1 == 0 ? g0 : g4;
                if (!tbl.ContainsKey(ex.Item2))
                    throw new Exception("필수 파티션이 없습니다: " + ex.Item2 + " (TB710FU 기기가 아닙니다!)");
                var r = tbl[ex.Item2];
                if (r.First != ex.Item3 || r.Last != ex.Item4)
                    throw new Exception(string.Format("파티션 {0} 위치 불일치({1}-{2}). 안전을 위해 설치를 중단합니다.", ex.Item2, r.First, r.Last));
            }

            ulong aAct = (g4["boot_a"].Attr >> 50) & 1UL;
            ulong bAct = g4.ContainsKey("boot_b") ? ((g4["boot_b"].Attr >> 50) & 1UL) : 0UL;
            AppendLog(string.Format("슬롯 상태: A active={0}, B active={1}", aAct, bAct));
            if (aAct != 1 || bAct == 1)
                throw new Exception("현재 B 슬롯이 활성 상태입니다! A 슬롯 상태에서만 설치해야 합니다.");

            AppendLog(string.Format("보안 버전(롤백 인덱스): 기기={0} / 이번 롬={1}", devRI, romRI));
            if (devRI > romRI)
                throw new Exception(string.Format("기기의 롤백 인덱스({0})가 이번 롬({1})보다 높습니다! 설치를 안전하게 중단합니다.", devRI, romRI));

            if (g4.ContainsKey("pvmfw_a"))
            {
                var pf = g4["pvmfw_a"];
                long pfSectors = pf.Last - pf.First + 1;
                string px = WriteEdlXml(workDir, "read-pvmfw.xml",
                    string.Format("  <read SECTOR_SIZE_IN_BYTES=\"4096\" file_sector_offset=\"0\" filename=\"dev-pvmfw.bin\" num_partition_sectors=\"{0}\" physical_partition_number=\"4\" start_sector=\"{1}\" />", pfSectors, pf.First));
                SendEdlXml(fh, comArg, imagesDir, workDir, px, ct, true);
                byte[] pfBytes = File.ReadAllBytes(devPvmfwPath);
                string pfHex = BitConverter.ToString(pfBytes).Replace("-", "").ToLowerInvariant();
                if (pfHex.Contains(ExpectedPvmfwHex))
                {
                    AppendLog("[OK] pvmfw_a 해시 일치 확인 (부팅 corrupt 위험 없음).");
                    File.Delete(devPvmfwPath);
                }
                else
                {
                    File.Copy(devPvmfwPath, Path.Combine(workDir, "dev-pvmfw.bin"), true);
                    File.Delete(devPvmfwPath);
                    throw new Exception("기기의 pvmfw_a 해시가 ZUI 17.5.04.025 기준값과 다릅니다! (work\\dev-pvmfw.bin에 백업됨) 안전을 위해 설치를 중단합니다.");
                }
            }

            AppendLog(string.Format("[PASS] 기기 안전 검증 완료 (TB710FU, A 슬롯, 롤백·pvmfw 정상, 지역={0}, 루팅={1}).", region, useKsu ? "KSU" : "비루팅"));
            if (checkOnly)
            {
                ShowMsg("기기 사전 안전 검사를 100% 통과했습니다!\n(기기에 아무것도 쓰지 않았습니다.)\n\n이제 [③ 원클릭 롬 설치] 탭에서 안심하고 설치를 시작하실 수 있습니다.",
                    "사전 안전 검사 통과", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            // 5. Flash 15 partitions
            AppendLog("5단계: 15개 파티션 기록 중 (약 8~10분 소요, 절대 케이블을 뽑지 마세요!)...");
            SetStatus("5단계: 태블릿에 롬 이미지 기록 중 (절대 케이블 분리 금지)...", 45);
            int flashedCount = 0;
            SendEdlXml(fh, comArg, imagesDir, workDir, planXml, ct, false, line =>
            {
                if (line.IndexOf("Finished sector", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    line.IndexOf("Opening", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    flashedCount++;
                    int pct = Math.Min(82, 45 + flashedCount * 2);
                    SetStatus("5단계: 태블릿에 롬 이미지 기록 중...", pct);
                }
            });
            AppendLog("15개 파티션 기록 완료!");

            // 6. Verify SHA-256 of all 15 written partitions on UFS
            AppendLog("6단계: 기록된 15개 파티션 전체 SHA-256 재검사 중...");
            SetStatus("6단계: 기록된 내용 재검사 중...", 86);
            var vLines = items.Select(it =>
                string.Format("  <getsha256digest SECTOR_SIZE_IN_BYTES=\"4096\" num_partition_sectors=\"{0}\" physical_partition_number=\"{1}\" start_sector=\"{2}\" />",
                    it.NumSectors, it.Lun, it.StartSector)).ToArray();
            string vOut = SendEdlXml(fh, comArg, imagesDir, workDir, WriteEdlXml(workDir, "verify.xml", vLines), ct);
            var matches = Regex.Matches(vOut, @"Digest ([0-9A-Fa-f]{64})");
            if (matches.Count != items.Count)
                throw new Exception(string.Format("기록 재검사 응답 개수 불일치 (예상 {0}, 실제 {1})", items.Count, matches.Count));

            int bad = 0;
            for (int i = 0; i < items.Count; i++)
            {
                string got = matches[i].Groups[1].Value.ToUpperInvariant();
                bool ok = got == sums[items[i].Filename];
                if (!ok) bad++;
                AppendLog(string.Format("  {0}  {1}", ok ? "OK " : "BAD", items[i].Filename));
            }
            if (bad > 0)
                throw new Exception("기록 검증 실패 " + bad + "건! 케이블을 확인하고 다시 설치하거나 레노버 RSA로 복구하세요.");

            // 7. Auto wipe on first boot if WIPE selected
            if (!noWipe)
            {
                SetStatus("7단계: 첫 부팅 자동 초기화 예약 중...", 94);
                string misc0 = Path.Combine(imagesDir, "misc0.bin");
                string miscW = Path.Combine(imagesDir, "misc-wipe.bin");
                if (File.Exists(misc0)) File.Delete(misc0);
                SendEdlXml(fh, comArg, imagesDir, workDir, WriteEdlXml(workDir, "read-misc.xml", "  <read SECTOR_SIZE_IN_BYTES=\"4096\" file_sector_offset=\"0\" filename=\"misc0.bin\" num_partition_sectors=\"1\" physical_partition_number=\"0\" start_sector=\"9096\" />"), ct, true);
                byte[] m = File.ReadAllBytes(misc0);
                Array.Clear(m, 0, Math.Min(2048, m.Length));
                byte[] cmd = Encoding.ASCII.GetBytes("boot-recovery");
                Array.Copy(cmd, 0, m, 0, cmd.Length);
                byte[] rec = Encoding.ASCII.GetBytes("recovery\n--wipe_data\n--reason=TB710FU_OneUI9_Release_v1.0\n");
                Array.Copy(rec, 0, m, 64, rec.Length);
                File.WriteAllBytes(miscW, m);
                SendEdlXml(fh, comArg, imagesDir, workDir, WriteEdlXml(workDir, "write-misc.xml", "  <program SECTOR_SIZE_IN_BYTES=\"4096\" num_partition_sectors=\"1\" physical_partition_number=\"0\" start_sector=\"9096\" file_sector_offset=\"0\" filename=\"misc-wipe.bin\" sparse=\"false\" />"), ct);
                File.Delete(misc0);
                File.Delete(miscW);
                AppendLog("첫 부팅 자동 초기화 예약 완료.");
            }

            // 8. Reboot device
            SetStatus("8단계: 태블릿 자동 재부팅 중...", 98);
            SendEdlXml(fh, comArg, imagesDir, workDir, WriteEdlXml(workDir, "reset.xml", "  <power value=\"reset\" />"), ct);
            AppendLog("설치 완료! 태블릿이 자동으로 재부팅됩니다. (첫 부팅은 약 3~5분 걸릴 수 있습니다.)");
            ShowMsg(
                "TB710FU One UI 9.0 설치와 15개 파티션 무결성 재검사가 100% 완료되었습니다!\n\n" +
                "태블릿이 자동으로 재부팅됩니다.\n첫 부팅(초기화 포함)은 약 3~5분 정도 걸릴 수 있으니 잠시 기다려 주세요.",
                "설치 완료!", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }

        private string WriteEdlXml(string workDir, string name, params string[] lines)
        {
            string p = Path.Combine(workDir, name);
            File.WriteAllText(p, "<?xml version=\"1.0\" ?>\n<data>\n" + string.Join("\n", lines) + "\n</data>\n", new UTF8Encoding(false));
            return p;
        }

        private string SendEdlXml(string fh, string comArg, string imagesDir, string workDir, string xmlPath, CancellationToken ct, bool readMode = false, Action<string> onLine = null)
        {
            string args = string.Format("--port={0} --sendxml=\"{1}\" --search_path=\"{2}\" --memoryname=ufs --noprompt --zlpawarehost=1{3}",
                comArg, xmlPath, imagesDir, readMode ? " --convertprogram2read" : "");
            var r = RunProcess(fh, args, imagesDir, ct, onLine);
            if (!r.Item2.Contains("All Finished Successfully"))
            {
                File.WriteAllText(Path.Combine(workDir, "last-error.txt"), r.Item2, Encoding.UTF8);
                throw new Exception("fh_loader 작업 실패 (" + Path.GetFileName(xmlPath) + "). work\\last-error.txt를 확인하세요.");
            }
            return r.Item2;
        }

        // =====================================================================
        // Tab 4: Optional Root Helpers
        // =====================================================================
        private async Task InstallKsuApkAsync(CancellationToken ct)
        {
            string dev = GetFirstAdbDevice(ct);
            if (dev == null) throw new Exception("ADB 연결된 태블릿이 없습니다.");
            string optDir = Path.Combine(_romDir, "optional_root");
            string apk = Directory.Exists(optDir) ? Directory.GetFiles(optDir, "KernelSU_Next*.apk").FirstOrDefault() : null;
            if (apk == null) throw new Exception("optional_root 폴더에서 KernelSU Next APK 파일을 찾지 못했습니다.");

            AppendLog("KernelSU Next 앱 설치 중: " + Path.GetFileName(apk));
            var r = RunProcess(GetAdbExe(), string.Format("install -r \"{0}\"", apk), _romDir, ct);
            AppendLog(r.Item2.Trim());
            if (r.Item1 != 0 || !r.Item2.Contains("Success"))
                throw new Exception("KernelSU Next APK 설치 실패:\n" + r.Item2);
            ShowMsg("KernelSU Next 관리 앱 설치가 완료되었습니다!\n\n※ 주의: 앱 홈 화면의 '직접 설치' 버튼은 절대 누르지 마세요.", "설치 완료", MessageBoxButtons.OK, MessageBoxIcon.Information);
            await Task.FromResult(0);
        }

        private async Task PushOptionalRootModulesAsync(CancellationToken ct)
        {
            string dev = GetFirstAdbDevice(ct);
            if (dev == null) throw new Exception("ADB 연결된 태블릿이 없습니다.");
            string optDir = Path.Combine(_romDir, "optional_root");
            if (!Directory.Exists(optDir)) throw new Exception("optional_root 폴더가 없습니다.");

            var zips = Directory.GetFiles(optDir, "*.zip");
            if (zips.Length == 0) throw new Exception("전송할 모듈(.zip) 파일이 없습니다.");

            foreach (var z in zips)
            {
                string fn = Path.GetFileName(z);
                AppendLog("전송 중: " + fn + " -> /sdcard/Download/");
                var r = RunProcess(GetAdbExe(), string.Format("push \"{0}\" \"/sdcard/Download/{1}\"", z, fn), _romDir, ct);
                if (r.Item1 != 0) throw new Exception(fn + " 전송 실패: " + r.Item2);
            }
            ShowMsg("선택 모듈 파일들을 태블릿 Download 폴더로 전송했습니다!\n\nKernelSU Next 앱 → 모듈 탭 → 설치에서 필요한 모듈만 선택해 설치한 뒤 재부팅하세요.",
                "전송 완료", MessageBoxButtons.OK, MessageBoxIcon.Information);
            await Task.FromResult(0);
        }

        private async Task RebootNormalAsync(CancellationToken ct)
        {
            string dev = GetFirstAdbDevice(ct);
            if (dev == null) throw new Exception("ADB 연결된 태블릿이 없습니다.");
            RunProcess(GetAdbExe(), "reboot", _romDir, ct);
            AppendLog("태블릿 재부팅 명령을 전송했습니다.");
            await Task.FromResult(0);
        }
    }
}
