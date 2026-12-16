Option Strict On
Option Explicit On

''' <summary>
''' 常時最前面のミニ表示フォーム。現在ライフと次回回復までの残り時間だけを大きく表示する。
''' 位置とサイズは呼び出し側(Form1)が My.Settings へ保存する。
''' </summary>
Public Class MiniForm
    Inherits Form

    Private ReadOnly lblLife As New Label()
    Private ReadOnly lblRemaining As New Label()
    Private ReadOnly btnBack As New Button()

    ''' <summary>通常表示へ戻るボタン、または閉じる操作で発生する。</summary>
    Public Event BackRequested As EventHandler

    Public Sub New()
        Text = "ヘブバンライフタイマー(ミニ)"
        TopMost = True
        FormBorderStyle = FormBorderStyle.SizableToolWindow
        MinimumSize = New Size(180, 80)
        ShowInTaskbar = False
        StartPosition = FormStartPosition.Manual

        lblLife.AutoSize = False
        lblLife.Font = New Font("Yu Gothic UI", 28.0F, FontStyle.Bold)
        lblLife.TextAlign = ContentAlignment.MiddleCenter
        lblLife.Dock = DockStyle.Top
        lblLife.Height = 48
        lblLife.Text = "LIFE -"

        lblRemaining.AutoSize = False
        lblRemaining.Font = New Font("Yu Gothic UI", 20.0F)
        lblRemaining.TextAlign = ContentAlignment.MiddleCenter
        lblRemaining.Dock = DockStyle.Fill
        lblRemaining.Text = "--:--:--"

        btnBack.Text = "通常表示に戻る"
        btnBack.Dock = DockStyle.Bottom
        btnBack.Height = 26
        AddHandler btnBack.Click, Sub() RaiseEvent BackRequested(Me, EventArgs.Empty)

        Controls.Add(lblRemaining)
        Controls.Add(lblLife)
        Controls.Add(btnBack)
    End Sub

    ''' <summary>表示内容を更新する(Form1のタイマーから毎秒呼ばれる)。</summary>
    Public Sub UpdateDisplay(life As Integer, remainingText As String)
        lblLife.Text = $"LIFE {life} / {LifeTimerLogic.MaxLife}"
        lblRemaining.Text = remainingText
    End Sub

    Protected Overrides Sub OnFormClosing(e As FormClosingEventArgs)
        ' 閉じる操作では終了せず通常表示へ戻す(位置・サイズ保存はForm1側)
        If e.CloseReason = CloseReason.UserClosing Then
            e.Cancel = True
            RaiseEvent BackRequested(Me, EventArgs.Empty)
        End If
        MyBase.OnFormClosing(e)
    End Sub
End Class
