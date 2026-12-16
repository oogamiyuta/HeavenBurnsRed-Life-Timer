Option Strict On
Option Explicit On

Imports System.Drawing
Imports System.IO
Imports Microsoft.Win32
Imports System.Speech.Synthesis ' テキスト読み上げ用

''' <summary>
''' ヘブバンライフタイマー本体。
''' 回復管理は「次回回復の絶対時刻(DateTime)」で行い、1秒タイマーは表示更新と
''' 到達判定だけを担当する。そのためスリープやアプリ終了を挟んでもずれが蓄積しない。
''' 状態と設定は My.Settings に保存し、旧版 timer_data.csv からは初回に移行する。
''' </summary>
Public Class Form1
    ' 現在ライフ(0〜5)
    Private _currentLife As Integer
    ' 次回回復の絶対時刻。満タン・停止中は Nothing
    Private _nextRecoveryAt As DateTime?
    ' カウント中か(停止中は _pausedRemaining に残り時間を保持)
    Private _running As Boolean
    Private _pausedRemaining As TimeSpan = TimeSpan.Zero
    ' UI同期中フラグ(ValueChangedの再入防止)
    Private _syncingUi As Boolean
    ' トレイメニューから終了が選ばれたか
    Private _exitRequested As Boolean
    ' 音声合成のためのSpeechSynthesizer
    Private ReadOnly synthesizer As New SpeechSynthesizer()
    ' トレイ常駐用
    Private _trayIcon As NotifyIcon
    ' ミニ表示フォーム(遅延生成)
    Private _miniForm As MiniForm
    ' 保存ファイル名(旧版互換の移行元・書き戻し先)
    Private Const SaveFileName As String = "timer_data.csv"

    ' 保存先(%AppData%配下のアプリ用フォルダ。Program Files配下にインストールされても標準ユーザーで保存できる)
    Private Shared ReadOnly Property SaveFilePath As String
        Get
            Return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "大狼ユタ", "ヘブバンライフタイマー(公開版)", SaveFileName)
        End Get
    End Property

    ' 旧版の保存先候補(実行ファイル横、作業ディレクトリ、旧製品名のインストール先)
    Private Shared Function LegacySaveFilePaths() As String()
        Dim paths As New List(Of String) From {
            Path.Combine(AppContext.BaseDirectory, SaveFileName),
            Path.Combine(Environment.CurrentDirectory, SaveFileName),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "大狼ユタ", "ヘブバンライフタイマー", SaveFileName),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), "大狼ユタ", "ヘブバンライフタイマー", SaveFileName)
        }
        ' 旧版を既定以外のフォルダへインストールしていた場合に備え、
        ' アンインストール情報に残る旧製品名のInstallLocationも候補に加える
        For Each hive In {RegistryHive.LocalMachine, RegistryHive.CurrentUser}
            For Each view In {RegistryView.Registry64, RegistryView.Registry32}
                Try
                    Using baseKey = RegistryKey.OpenBaseKey(hive, view),
                          uninstallKey = baseKey.OpenSubKey("SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall")
                        If uninstallKey Is Nothing Then Continue For
                        For Each subKeyName In uninstallKey.GetSubKeyNames()
                            Using productKey = uninstallKey.OpenSubKey(subKeyName)
                                If productKey Is Nothing Then Continue For
                                If String.Equals(TryCast(productKey.GetValue("DisplayName"), String), "ヘブバンライフタイマー", StringComparison.Ordinal) Then
                                    Dim installLocation = TryCast(productKey.GetValue("InstallLocation"), String)
                                    If Not String.IsNullOrWhiteSpace(installLocation) Then
                                        paths.Add(Path.Combine(installLocation, SaveFileName))
                                    End If
                                End If
                            End Using
                        Next
                    End Using
                Catch
                    ' レジストリが読めなくても他の候補で移行を試みる
                End Try
            Next
        Next
        Return paths.ToArray()
    End Function

    ' 旧版のtimer_data.csvが実行ファイル横などにあれば%AppData%配下へ移行する
    Private Shared Sub MigrateLegacySaveFile()
        Try
            If File.Exists(SaveFilePath) Then Return
            For Each legacyPath In LegacySaveFilePaths()
                If Not String.Equals(Path.GetFullPath(legacyPath), Path.GetFullPath(SaveFilePath), StringComparison.OrdinalIgnoreCase) AndAlso File.Exists(legacyPath) Then
                    Directory.CreateDirectory(Path.GetDirectoryName(SaveFilePath))
                    File.Copy(legacyPath, SaveFilePath)
                    Return
                End If
            Next
        Catch
            ' 移行に失敗しても起動は続ける(読み込み側で旧パスへフォールバックする)
        End Try
    End Sub

    ' フォームロード時の初期設定
    Private Sub Form1_Load(sender As Object, e As EventArgs) Handles MyBase.Load
        SetupTrayIcon()
        LoadState()
        timerCountdown.Interval = 1000 ' 1秒間隔(表示更新と回復到達判定のみ)
        timerCountdown.Start()
        UpdateDisplay()
    End Sub

    ' 閉じるボタンでは終了せずトレイへ格納する(終了はトレイメニューから)
    Private Sub Form1_FormClosing(sender As Object, e As FormClosingEventArgs) Handles Me.FormClosing
        SaveState()
        SaveMiniBounds()
        If Not _exitRequested AndAlso e.CloseReason = CloseReason.UserClosing Then
            e.Cancel = True
            HideToTray()
        ElseIf _trayIcon IsNot Nothing Then
            _trayIcon.Visible = False
            _trayIcon.Dispose()
        End If
    End Sub

    ' 最小化でもトレイへ格納する
    Private Sub Form1_Resize(sender As Object, e As EventArgs) Handles Me.Resize
        If WindowState = FormWindowState.Minimized Then
            HideToTray()
        End If
    End Sub

    Private Sub HideToTray()
        Hide()
        If _trayIcon IsNot Nothing Then
            _trayIcon.ShowBalloonTip(3000, "ヘブバンライフタイマー",
                "トレイに常駐しています。アイコンのダブルクリックで表示、右クリックメニューから終了できます。",
                ToolTipIcon.Info)
        End If
    End Sub

    Private Sub ShowMainForm()
        Show()
        WindowState = FormWindowState.Normal
        Activate()
    End Sub

    ' トレイアイコンとメニューの構築
    Private Sub SetupTrayIcon()
        Dim menu As New ContextMenuStrip()
        Dim itemShow As New ToolStripMenuItem("表示")
        AddHandler itemShow.Click, Sub() ShowMainForm()
        Dim itemMini As New ToolStripMenuItem("ミニ表示")
        AddHandler itemMini.Click, Sub() ShowMiniForm()
        Dim itemConsume As New ToolStripMenuItem("ライフを1消費")
        AddHandler itemConsume.Click, Sub() ConsumeLife()
        Dim itemExit As New ToolStripMenuItem("終了")
        AddHandler itemExit.Click, Sub()
                                       _exitRequested = True
                                       Close()
                                   End Sub
        menu.Items.AddRange({itemShow, itemMini, itemConsume, New ToolStripSeparator(), itemExit})

        _trayIcon = New NotifyIcon With {
            .Icon = SystemIcons.Application,
            .Text = "ヘブバンライフタイマー",
            .ContextMenuStrip = menu,
            .Visible = True
        }
        AddHandler _trayIcon.DoubleClick, Sub() ShowMainForm()
        AddHandler _trayIcon.BalloonTipClicked, Sub() ShowMainForm()
    End Sub

    ' 状態と設定をMy.Settingsへ保存する(旧版互換CSVも併せて書き戻す)
    Private Sub SaveState()
        Try
            With My.Settings
                .HasSavedState = True
                .CurrentLife = _currentLife
                .NextRecoveryAt = If(_nextRecoveryAt.HasValue, _nextRecoveryAt.Value, DateTime.MinValue)
                .IsRunning = _running
                .PausedRemainingSeconds = _pausedRemaining.TotalSeconds
                .TargetLife = CInt(numTarget.Value)
                .NotifyMode = Math.Max(0, cmbNotify.SelectedIndex)
                .VoiceEnabled = chkVoice.Checked
                .Save()
            End With
        Catch ex As Exception
            MessageBox.Show("タイマーのデータ保存中にエラーが発生しました。", "エラー")
        End Try
        SaveLegacyCsv()
    End Sub

    ' 旧版でも読める形式(残り秒数,現在時刻,ライフ)でCSVへ書き戻す
    Private Sub SaveLegacyCsv()
        Try
            Dim remainingSeconds = CInt(Math.Ceiling(CurrentRemaining().TotalSeconds))
            Directory.CreateDirectory(Path.GetDirectoryName(SaveFilePath))
            Using writer As New StreamWriter(SaveFilePath)
                writer.WriteLine($"{remainingSeconds},{DateTime.Now:O},{_currentLife}")
            End Using
        Catch
            ' 互換用CSVの失敗で本体の動作は止めない
        End Try
    End Sub

    ' 状態と設定を読み込む。My.Settingsが未保存なら旧版CSVから移行する
    Private Sub LoadState()
        _syncingUi = True
        Try
            CheckBox1.Checked = True ' デザイナ既定のTopMost=Trueと表示を合わせる
            numTarget.Value = Math.Max(1, Math.Min(LifeTimerLogic.MaxLife, My.Settings.TargetLife))
            cmbNotify.SelectedIndex = If(My.Settings.NotifyMode = LifeTimerLogic.NotifyFullOnly, 1, 0)
            chkVoice.Checked = My.Settings.VoiceEnabled

            Dim recoveredWhileClosed = 0
            Dim reachedFullWhileClosed = False
            If My.Settings.HasSavedState Then
                _currentLife = LifeTimerLogic.ClampLife(My.Settings.CurrentLife)
                _running = My.Settings.IsRunning AndAlso _currentLife < LifeTimerLogic.MaxLife
                _pausedRemaining = TimeSpan.FromSeconds(Math.Max(0, My.Settings.PausedRemainingSeconds))
                If _running AndAlso My.Settings.NextRecoveryAt > DateTime.MinValue Then
                    _nextRecoveryAt = My.Settings.NextRecoveryAt
                Else
                    _running = False
                    _nextRecoveryAt = Nothing
                End If
            Else
                LoadLegacyCsv()
            End If

            ' 終了・スリープ中に過ぎた回復を絶対時刻から一括反映する
            If _running Then
                Dim advanced = LifeTimerLogic.Advance(_currentLife, _nextRecoveryAt, DateTime.Now)
                _currentLife = advanced.Life
                _nextRecoveryAt = advanced.NextRecoveryAt
                recoveredWhileClosed = advanced.RecoveredCount
                reachedFullWhileClosed = advanced.ReachedFull
                If _currentLife >= LifeTimerLogic.MaxLife Then _running = False
            End If
            Life.Value = _currentLife

            ' 次回回復までの残り時間を入力欄へ反映しておく
            Dim remaining = CurrentRemaining()
            txtHours.Text = CInt(remaining.TotalHours).ToString("00")
            txtMinutes.Text = remaining.Minutes.ToString("00")
            txtSeconds.Text = remaining.Seconds.ToString("00")

            If recoveredWhileClosed > 0 Then
                NotifyRecovery(recoveredWhileClosed, reachedFullWhileClosed)
            End If
            If _running Then
                SpeakNotification($"前回の情報からタイマーを再開しています。現在のライフは{_currentLife}個です。誤差がある場合は修正をお願いします。")
            End If
        Finally
            _syncingUi = False
        End Try
        SaveState()
    End Sub

    ' 旧版timer_data.csv(残り秒数,保存時刻,ライフ)を絶対時刻へ変換して取り込む
    Private Sub LoadLegacyCsv()
        MigrateLegacySaveFile()
        Dim loadPath As String = SaveFilePath
        If Not File.Exists(loadPath) Then
            For Each legacyPath In LegacySaveFilePaths()
                If File.Exists(legacyPath) Then
                    loadPath = legacyPath
                    Exit For
                End If
            Next
        End If
        If Not File.Exists(loadPath) Then Return
        Try
            Using reader As New StreamReader(loadPath)
                Dim line As String = reader.ReadLine()
                If String.IsNullOrEmpty(line) Then Return
                Dim parts As String() = line.Split(","c)
                If parts.Length < 3 Then Return
                Dim savedRemainingSeconds As Integer = Integer.Parse(parts(0))
                Dim savedTimestamp As DateTime = DateTime.Parse(parts(1))
                _currentLife = LifeTimerLogic.ClampLife(Integer.Parse(parts(2)))
                If _currentLife < LifeTimerLogic.MaxLife Then
                    ' 保存時刻+残り秒数=次回回復の絶対時刻
                    _nextRecoveryAt = savedTimestamp.AddSeconds(savedRemainingSeconds)
                    _running = True
                End If
            End Using
        Catch ex As Exception
            SpeakNotification("タイマーのデータ読み込み中にエラーが発生しました。")
        End Try
    End Sub

    ' 現在の残り時間(カウント中は絶対時刻との差、停止中は保持値)
    Private Function CurrentRemaining() As TimeSpan
        If _running Then Return LifeTimerLogic.Remaining(_nextRecoveryAt, DateTime.Now)
        Return _pausedRemaining
    End Function

    ' 設定ボタン: 入力した残り時間を次回回復時刻へ変換する
    Private Sub btnSet_Click(sender As Object, e As EventArgs) Handles btnSet.Click
        Dim totalSeconds As Integer
        If Not TryReadRemainingInput(totalSeconds) Then Return
        If _currentLife >= LifeTimerLogic.MaxLife Then
            NotifyUser("ライフが満タンのため、時間を設定できません。")
            Return
        End If
        If _running Then
            _nextRecoveryAt = DateTime.Now.AddSeconds(totalSeconds)
        Else
            _pausedRemaining = TimeSpan.FromSeconds(totalSeconds)
        End If
        SaveState()
        UpdateDisplay()
    End Sub

    ' 入力欄(時・分・秒)を検証して合計秒数を返す
    Private Function TryReadRemainingInput(ByRef totalSeconds As Integer) As Boolean
        Dim hours As Integer
        Dim minutes As Integer
        Dim seconds As Integer
        If Not Integer.TryParse(txtHours.Text, hours) OrElse hours < 0 Then
            NotifyUser("正しい時を入力してください。")
            Return False
        End If
        If Not Integer.TryParse(txtMinutes.Text, minutes) OrElse minutes < 0 OrElse minutes >= 60 Then
            NotifyUser("正しい分を入力してください。")
            Return False
        End If
        If Not Integer.TryParse(txtSeconds.Text, seconds) OrElse seconds < 0 OrElse seconds >= 60 Then
            NotifyUser("正しい秒を入力してください。")
            Return False
        End If
        totalSeconds = (hours * 3600) + (minutes * 60) + seconds
        Return True
    End Function

    ' タイマーの開始ボタン(停止中の残り時間から再開する)
    Private Sub btnStart_Click(sender As Object, e As EventArgs) Handles btnStart.Click
        If _currentLife >= LifeTimerLogic.MaxLife Then
            NotifyUser("ライフは満タンです。")
            Return
        End If
        If _running Then Return
        If _pausedRemaining <= TimeSpan.Zero Then
            Dim totalSeconds As Integer
            If Not TryReadRemainingInput(totalSeconds) Then Return
            If totalSeconds <= 0 Then
                NotifyUser("時間を設定してください。")
                Return
            End If
            _pausedRemaining = TimeSpan.FromSeconds(totalSeconds)
        End If
        _nextRecoveryAt = DateTime.Now.Add(_pausedRemaining)
        _pausedRemaining = TimeSpan.Zero
        _running = True
        SaveState()
        UpdateDisplay()
    End Sub

    ' タイマーの停止ボタン(残り時間を保持して一時停止する)
    Private Sub btnStop_Click(sender As Object, e As EventArgs) Handles btnStop.Click
        If Not _running Then Return
        _pausedRemaining = LifeTimerLogic.Remaining(_nextRecoveryAt, DateTime.Now)
        _nextRecoveryAt = Nothing
        _running = False
        SaveState()
        UpdateDisplay()
    End Sub

    ' ライフを1消費するボタン(トレイメニューからも呼ばれる)
    Private Sub btnConsume_Click(sender As Object, e As EventArgs) Handles btnConsume.Click
        ConsumeLife()
    End Sub

    Private Sub ConsumeLife()
        If _running OrElse _currentLife >= LifeTimerLogic.MaxLife Then
            Dim result = LifeTimerLogic.Consume(_currentLife, _nextRecoveryAt, DateTime.Now)
            If Not result.Consumed Then
                NotifyUser("消費できるライフがありません。")
                Return
            End If
            _currentLife = result.Life
            _nextRecoveryAt = result.NextRecoveryAt
            _running = _nextRecoveryAt.HasValue
            _pausedRemaining = TimeSpan.Zero
        Else
            ' 停止中は残り時間を保ったままライフだけ減らす
            If _currentLife <= 0 Then
                NotifyUser("消費できるライフがありません。")
                Return
            End If
            _currentLife -= 1
        End If
        SaveState()
        UpdateDisplay()
    End Sub

    ' 1秒ごとの表示更新と回復到達判定(減算はしない)
    Private Sub timerCountdown_Tick(sender As Object, e As EventArgs) Handles timerCountdown.Tick
        If _running Then
            Dim advanced = LifeTimerLogic.Advance(_currentLife, _nextRecoveryAt, DateTime.Now)
            If advanced.RecoveredCount > 0 Then
                _currentLife = advanced.Life
                _nextRecoveryAt = advanced.NextRecoveryAt
                If _currentLife >= LifeTimerLogic.MaxLife Then _running = False
                SaveState()
                NotifyRecovery(advanced.RecoveredCount, advanced.ReachedFull)
            End If
        End If
        UpdateDisplay()
    End Sub

    ' 回復時の通知(Windows通知と音声通知を設定に従って出す)
    Private Sub NotifyRecovery(recoveredCount As Integer, reachedFull As Boolean)
        Dim message As String
        If reachedFull Then
            message = "スタミナがマックスまで回復しました。"
        ElseIf recoveredCount > 1 Then
            message = $"ライフが{recoveredCount}個回復しました。現在のライフは{_currentLife}個です。"
        Else
            message = $"ライフが増加しました。現在のライフは{_currentLife}個です。"
        End If
        If LifeTimerLogic.ShouldNotify(Math.Max(0, cmbNotify.SelectedIndex), recoveredCount, reachedFull) Then
            If _trayIcon IsNot Nothing Then
                _trayIcon.ShowBalloonTip(5000, "ヘブバンライフタイマー", message, ToolTipIcon.Info)
            End If
            SpeakNotification(message)
        End If
    End Sub

    ' 表示の更新(通常フォーム・ミニ表示・トレイ)
    Private Sub UpdateDisplay()
        Dim now = DateTime.Now
        Dim remaining = CurrentRemaining()
        Dim remainingText = If(_currentLife >= LifeTimerLogic.MaxLife, "満タン", LifeTimerLogic.FormatRemaining(remaining))
        lblTimer.Text = remainingText

        Dim nextText = If(_running AndAlso _nextRecoveryAt.HasValue,
                          _nextRecoveryAt.Value.ToString("yyyy/MM/dd HH:mm:ss"), "-")
        Dim fullAt = ReachDisplayTime(LifeTimerLogic.MaxLife, now)
        AddDate.Text = "次回ライフ追加日時" & vbCrLf & nextText &
                       vbCrLf & "ライフMAX日時" & vbCrLf & fullAt

        Dim target = CInt(numTarget.Value)
        If target <= _currentLife Then
            lblReach.Text = $"ライフ{target}到達済み"
        ElseIf _running Then
            lblReach.Text = $"ライフ{target}到達: {ReachDisplayTime(target, now)}"
        ElseIf _pausedRemaining > TimeSpan.Zero Then
            lblReach.Text = $"ライフ{target}到達(今再開した場合): {ReachDisplayTime(target, now)}"
        Else
            lblReach.Text = $"ライフ{target}到達: 開始後に計算"
        End If

        btnStart.Enabled = Not _running AndAlso _currentLife < LifeTimerLogic.MaxLife
        btnStop.Enabled = _running
        btnConsume.Enabled = _currentLife > 0

        _syncingUi = True
        Try
            If CInt(Life.Value) <> _currentLife Then Life.Value = _currentLife
        Finally
            _syncingUi = False
        End Try

        If _trayIcon IsNot Nothing Then
            Dim trayText = $"ヘブバンライフタイマー ライフ{_currentLife}/{LifeTimerLogic.MaxLife} 次回まで{remainingText}"
            _trayIcon.Text = If(trayText.Length > 63, trayText.Substring(0, 63), trayText)
        End If
        If _miniForm IsNot Nothing AndAlso _miniForm.Visible Then
            _miniForm.UpdateDisplay(_currentLife, remainingText)
        End If
    End Sub

    ' 目標ライフ到達時刻の表示文字列(カウント中・停止中どちらでも計算する)
    Private Function ReachDisplayTime(target As Integer, now As DateTime) As String
        If target <= _currentLife Then Return "到達済み"
        Dim reach As DateTime?
        If _running Then
            reach = LifeTimerLogic.ReachAt(_currentLife, target, _nextRecoveryAt)
        ElseIf _pausedRemaining > TimeSpan.Zero Then
            reach = LifeTimerLogic.ReachAtFromPaused(_currentLife, target, _pausedRemaining, now)
        End If
        If Not reach.HasValue Then Return "-"
        Return reach.Value.ToString("M/d HH:mm")
    End Function

    ' 誤差修正: 次回回復を1秒早める
    Private Sub errorcorrection_Click(sender As Object, e As EventArgs) Handles errorcorrection.Click
        If _running AndAlso _nextRecoveryAt.HasValue Then
            _nextRecoveryAt = _nextRecoveryAt.Value.AddSeconds(-1)
        ElseIf _pausedRemaining > TimeSpan.Zero Then
            _pausedRemaining = _pausedRemaining.Subtract(TimeSpan.FromSeconds(1))
            If _pausedRemaining < TimeSpan.Zero Then _pausedRemaining = TimeSpan.Zero
        Else
            Return
        End If
        SaveState()
        UpdateDisplay()
    End Sub

    ' 現在ライフの手動修正
    Private Sub Life_ValueChanged(sender As Object, e As EventArgs) Handles Life.ValueChanged
        If _syncingUi Then Return
        Dim newLife = LifeTimerLogic.ClampLife(CInt(Life.Value))
        If newLife >= LifeTimerLogic.MaxLife Then
            _currentLife = LifeTimerLogic.MaxLife
            _nextRecoveryAt = Nothing
            _running = False
            _pausedRemaining = TimeSpan.Zero
        ElseIf _currentLife >= LifeTimerLogic.MaxLife Then
            ' 満タンから下げたら、その時点から4時間後を次回回復として開始する
            _currentLife = newLife
            _nextRecoveryAt = DateTime.Now.Add(LifeTimerLogic.RecoveryInterval)
            _running = True
            _pausedRemaining = TimeSpan.Zero
        Else
            _currentLife = newLife
        End If
        SaveState()
        UpdateDisplay()
    End Sub

    ' 目標ライフの変更
    Private Sub numTarget_ValueChanged(sender As Object, e As EventArgs) Handles numTarget.ValueChanged
        If _syncingUi Then Return
        SaveState()
        UpdateDisplay()
    End Sub

    ' 通知モード・音声通知の変更
    Private Sub cmbNotify_SelectedIndexChanged(sender As Object, e As EventArgs) Handles cmbNotify.SelectedIndexChanged
        If _syncingUi Then Return
        SaveState()
    End Sub

    Private Sub chkVoice_CheckedChanged(sender As Object, e As EventArgs) Handles chkVoice.CheckedChanged
        If _syncingUi Then Return
        SaveState()
    End Sub

    ' ミニ表示へ切り替える
    Private Sub btnMini_Click(sender As Object, e As EventArgs) Handles btnMini.Click
        ShowMiniForm()
    End Sub

    Private Sub ShowMiniForm()
        If _miniForm Is Nothing Then
            _miniForm = New MiniForm()
            AddHandler _miniForm.BackRequested, Sub() HideMiniForm()
        End If
        Dim work = Screen.PrimaryScreen.WorkingArea
        Dim bounds = LifeTimerLogic.ClampMiniBounds(My.Settings.MiniLeft, My.Settings.MiniTop,
                                                    My.Settings.MiniWidth, My.Settings.MiniHeight,
                                                    work.Left, work.Top, work.Width, work.Height)
        _miniForm.SetBounds(bounds.Left, bounds.Top, bounds.Width, bounds.Height)
        _miniForm.UpdateDisplay(_currentLife, If(_currentLife >= LifeTimerLogic.MaxLife, "満タン",
                                          LifeTimerLogic.FormatRemaining(CurrentRemaining())))
        _miniForm.Show()
        Hide()
    End Sub

    Private Sub HideMiniForm()
        SaveMiniBounds()
        If _miniForm IsNot Nothing Then _miniForm.Hide()
        ShowMainForm()
    End Sub

    ' ミニ表示の位置とサイズを保存する
    Private Sub SaveMiniBounds()
        If _miniForm Is Nothing Then Return
        Try
            With My.Settings
                .MiniLeft = _miniForm.Left
                .MiniTop = _miniForm.Top
                .MiniWidth = _miniForm.Width
                .MiniHeight = _miniForm.Height
                .Save()
            End With
        Catch
            ' 保存できなくても表示切り替えは続ける
        End Try
    End Sub

    ' 音声通知(設定でオフの場合は読み上げない)
    Private Sub SpeakNotification(message As String)
        If Not chkVoice.Checked Then Return
        Try
            synthesizer.SpeakAsync(message)
        Catch ex As Exception
            MessageBox.Show("音声通知の生成中にエラーが発生しました。", "エラー")
        End Try
    End Sub

    ' 入力エラーなどの案内(音声オフ時はメッセージボックスで知らせる)
    Private Sub NotifyUser(message As String)
        If chkVoice.Checked Then
            SpeakNotification(message)
        Else
            MessageBox.Show(message, "ヘブバンライフタイマー")
        End If
    End Sub

    '------------------------------------------
    'UI
    '------------------------------------------
    Private Sub CheckBox1_CheckedChanged(sender As Object, e As EventArgs) Handles CheckBox1.CheckedChanged
        Me.TopMost = CheckBox1.Checked
    End Sub
End Class
