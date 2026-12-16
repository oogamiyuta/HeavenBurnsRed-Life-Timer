Imports System.IO
Imports Microsoft.VisualBasic.ApplicationServices

Namespace My
    ' The following events are available for MyApplication:
    ' Startup: Raised when the application starts, before the startup form is created.
    ' Shutdown: Raised after all application forms are closed.  This event is not raised if the application terminates abnormally.
    ' UnhandledException: Raised if the application encounters an unhandled exception.
    ' StartupNextInstance: Raised when launching a single-instance application and the application is already active. 
    ' NetworkAvailabilityChanged: Raised when the network connection is connected or disconnected.

    ' **NEW** ApplyApplicationDefaults: Raised when the application queries default values to be set for the application.

    ' Example:
    ' Private Sub MyApplication_ApplyApplicationDefaults(sender As Object, e As ApplyApplicationDefaultsEventArgs) Handles Me.ApplyApplicationDefaults
    '
    '   ' Setting the application-wide default Font:
    '   e.Font = New Font(FontFamily.GenericSansSerif, 12, FontStyle.Regular)
    '
    '   ' Setting the HighDpiMode for the Application:
    '   e.HighDpiMode = HighDpiMode.PerMonitorV2
    '
    '   ' If a splash dialog is used, this sets the minimum display time:
    '   e.MinimumSplashScreenDisplayTime = 4000
    ' End Sub

    Partial Friend Class MyApplication

        ' --selftest[=出力ファイル] で時刻計算ロジックの自己テストを実行し、
        ' 結果をファイルと標準出力へ書いて終了する(フォームは開かない)
        Private Sub MyApplication_Startup(sender As Object, e As StartupEventArgs) Handles Me.Startup
            Dim outputPath As String = Nothing
            For Each arg In e.CommandLine
                If arg = "--selftest" Then
                    outputPath = "selftest-result.txt"
                ElseIf arg.StartsWith("--selftest=", StringComparison.Ordinal) Then
                    outputPath = arg.Substring("--selftest=".Length)
                End If
            Next
            If outputPath Is Nothing Then Return

            Dim failures = Global.ヘブバンライフタイマー.LifeTimerLogic.RunSelfTests()
            ' My.Settings の既定値が読めることも確認する(保存はしない)
            Try
                Dim unused = My.Settings.HasSavedState
                Dim unused2 = My.Settings.NextRecoveryAt
                Dim unused3 = My.Settings.TargetLife
            Catch ex As Exception
                failures.Add("settings-readable: " & ex.GetType().Name)
            End Try

            Dim total = Global.ヘブバンライフタイマー.LifeTimerLogic.SelfTestCount + 1
            Dim lines As New List(Of String)()
            If failures.Count = 0 Then
                lines.Add($"SELFTEST PASS {total}/{total}")
            Else
                lines.Add($"SELFTEST FAIL {total - failures.Count}/{total}")
                For Each failure In failures
                    lines.Add("FAIL: " & failure)
                Next
            End If
            Dim text = String.Join(Environment.NewLine, lines)
            Try
                File.WriteAllText(outputPath, text)
            Catch
                ' ファイルへ書けなくても標準出力と終了コードで結果を伝える
            End Try
            Console.WriteLine(text)
            Environment.ExitCode = If(failures.Count = 0, 0, 1)
            e.Cancel = True
        End Sub

    End Class
End Namespace
