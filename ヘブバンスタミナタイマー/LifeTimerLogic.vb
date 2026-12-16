Option Strict On
Option Explicit On

''' <summary>
''' ライフ回復の時刻計算だけを担当する純粋ロジック(UI・保存・通知から分離)。
''' 状態は「現在ライフ」と「次回回復の絶対時刻(DateTime)」で表すため、
''' スリープやアプリ終了を挟んでも現在時刻との差から正確に再計算できる。
''' </summary>
Public Module LifeTimerLogic

    ''' <summary>ライフの最大値。</summary>
    Public Const MaxLife As Integer = 5

    ''' <summary>ライフ1回復にかかる時間(4時間)。</summary>
    Public ReadOnly RecoveryInterval As TimeSpan = TimeSpan.FromHours(4)

    ''' <summary>通知モード: 回復のたびに通知する。</summary>
    Public Const NotifyEveryRecovery As Integer = 0

    ''' <summary>通知モード: 満タンになった時だけ通知する。</summary>
    Public Const NotifyFullOnly As Integer = 1

    ''' <summary>Advance の結果。</summary>
    Public Structure AdvanceResult
        ''' <summary>再計算後の現在ライフ。</summary>
        Public Life As Integer
        ''' <summary>次回回復時刻。満タン(回復待ちなし)なら Nothing。</summary>
        Public NextRecoveryAt As DateTime?
        ''' <summary>この再計算で回復したライフ数。</summary>
        Public RecoveredCount As Integer
        ''' <summary>この再計算で満タンに到達したか。</summary>
        Public ReachedFull As Boolean
    End Structure

    ''' <summary>ライフ値を 0〜MaxLife に収める。</summary>
    Public Function ClampLife(life As Integer) As Integer
        Return Math.Max(0, Math.Min(MaxLife, life))
    End Function

    ''' <summary>
    ''' 次回回復時刻と現在時刻から、経過した回復をまとめて反映する。
    ''' スリープ・終了中に複数回回復していた場合も一括で進む。
    ''' </summary>
    Public Function Advance(life As Integer, nextRecoveryAt As DateTime?, now As DateTime) As AdvanceResult
        Dim result As New AdvanceResult With {
            .Life = ClampLife(life),
            .NextRecoveryAt = nextRecoveryAt,
            .RecoveredCount = 0,
            .ReachedFull = False
        }
        If result.Life >= MaxLife Then
            result.NextRecoveryAt = Nothing
            Return result
        End If
        If Not result.NextRecoveryAt.HasValue Then Return result

        While result.NextRecoveryAt.HasValue AndAlso now >= result.NextRecoveryAt.Value
            result.Life += 1
            result.RecoveredCount += 1
            If result.Life >= MaxLife Then
                result.Life = MaxLife
                result.NextRecoveryAt = Nothing
                result.ReachedFull = True
            Else
                result.NextRecoveryAt = result.NextRecoveryAt.Value.Add(RecoveryInterval)
            End If
        End While
        Return result
    End Function

    ''' <summary>次回回復までの残り時間。回復待ちがなければ TimeSpan.Zero。</summary>
    Public Function Remaining(nextRecoveryAt As DateTime?, now As DateTime) As TimeSpan
        If Not nextRecoveryAt.HasValue Then Return TimeSpan.Zero
        Dim diff = nextRecoveryAt.Value - now
        Return If(diff > TimeSpan.Zero, diff, TimeSpan.Zero)
    End Function

    ''' <summary>
    ''' 目標ライフへの到達時刻。すでに到達済み、または回復待ちがなく
    ''' 計算できない場合は Nothing を返す。
    ''' </summary>
    Public Function ReachAt(life As Integer, targetLife As Integer, nextRecoveryAt As DateTime?) As DateTime?
        Dim current = ClampLife(life)
        Dim target = ClampLife(targetLife)
        If target <= current Then Return Nothing
        If Not nextRecoveryAt.HasValue Then Return Nothing
        ' 次回回復で current+1、その後 (target-current-1) 回分の間隔が加わる
        Return nextRecoveryAt.Value.Add(TimeSpan.FromTicks(RecoveryInterval.Ticks * CLng(target - current - 1)))
    End Function

    ''' <summary>
    ''' 停止中(残り時間を保持している状態)から今再開した場合の到達時刻。
    ''' </summary>
    Public Function ReachAtFromPaused(life As Integer, targetLife As Integer, pausedRemaining As TimeSpan, now As DateTime) As DateTime?
        If pausedRemaining < TimeSpan.Zero Then pausedRemaining = TimeSpan.Zero
        Return ReachAt(life, targetLife, now.Add(pausedRemaining))
    End Function

    ''' <summary>Consume の結果。</summary>
    Public Structure ConsumeResult
        Public Life As Integer
        Public NextRecoveryAt As DateTime?
        ''' <summary>実際に消費できたか(ライフ0では False)。</summary>
        Public Consumed As Boolean
    End Structure

    ''' <summary>
    ''' ライフを1消費する。まず現在時刻まで回復を反映してから減らす。
    ''' 満タンから消費した場合は消費時点から4時間後が次回回復になる。
    ''' 回復待ちの途中で消費した場合は次回回復時刻を変えない。
    ''' </summary>
    Public Function Consume(life As Integer, nextRecoveryAt As DateTime?, now As DateTime) As ConsumeResult
        Dim advanced = Advance(life, nextRecoveryAt, now)
        Dim result As New ConsumeResult With {
            .Life = advanced.Life,
            .NextRecoveryAt = advanced.NextRecoveryAt,
            .Consumed = False
        }
        If result.Life <= 0 Then Return result
        Dim wasFull = Not result.NextRecoveryAt.HasValue
        result.Life -= 1
        result.Consumed = True
        If wasFull Then
            result.NextRecoveryAt = now.Add(RecoveryInterval)
        End If
        Return result
    End Function

    ''' <summary>通知モードと到達状況から、今回通知すべきかを判定する。</summary>
    Public Function ShouldNotify(notifyMode As Integer, recoveredCount As Integer, reachedFull As Boolean) As Boolean
        If recoveredCount <= 0 Then Return False
        If notifyMode = NotifyFullOnly Then Return reachedFull
        Return True
    End Function

    ''' <summary>残り時間を HH:MM:SS 形式にする(切り上げで表示し、0秒表示の早まりを防ぐ)。</summary>
    Public Function FormatRemaining(remaining As TimeSpan) As String
        If remaining < TimeSpan.Zero Then remaining = TimeSpan.Zero
        Dim totalSeconds = CLng(Math.Ceiling(remaining.TotalSeconds))
        Dim hours = totalSeconds \ 3600
        Dim minutes = (totalSeconds Mod 3600) \ 60
        Dim seconds = totalSeconds Mod 60
        Return $"{hours:00}:{minutes:00}:{seconds:00}"
    End Function

    ''' <summary>
    ''' ミニ表示の保存位置・サイズを作業領域内へ収める。
    ''' 保存値が未設定(-1以下)なら既定位置・既定サイズを返す。
    ''' </summary>
    Public Function ClampMiniBounds(left As Integer, top As Integer, width As Integer, height As Integer,
                                    workLeft As Integer, workTop As Integer, workWidth As Integer, workHeight As Integer) As (Left As Integer, Top As Integer, Width As Integer, Height As Integer)
        Const DefaultWidth As Integer = 260
        Const DefaultHeight As Integer = 120
        Const MinWidth As Integer = 180
        Const MinHeight As Integer = 80
        Dim w = If(width < MinWidth, DefaultWidth, Math.Min(width, Math.Max(MinWidth, workWidth)))
        Dim h = If(height < MinHeight, DefaultHeight, Math.Min(height, Math.Max(MinHeight, workHeight)))
        Dim l = If(left < 0, workLeft + Math.Max(0, workWidth - w - 16), left)
        Dim t = If(top < 0, workTop + 16, top)
        l = Math.Max(workLeft, Math.Min(l, workLeft + Math.Max(0, workWidth - w)))
        t = Math.Max(workTop, Math.Min(t, workTop + Math.Max(0, workHeight - h)))
        Return (l, t, w, h)
    End Function

    ''' <summary>
    ''' 自己テスト。失敗した項目の説明リストを返す(空なら全件成功)。
    ''' </summary>
    Public Function RunSelfTests() As List(Of String)
        Dim failures As New List(Of String)()
        Dim check As Action(Of Boolean, String) =
            Sub(ok, name)
                If Not ok Then failures.Add(name)
            End Sub

        Dim baseTime As New DateTime(2026, 12, 16, 17, 30, 0)

        ' 1. 回復時刻前は変化なし
        Dim r1 = Advance(2, baseTime.AddHours(1), baseTime)
        check(r1.Life = 2 AndAlso r1.RecoveredCount = 0 AndAlso r1.NextRecoveryAt.Value = baseTime.AddHours(1), "advance-before")

        ' 2. ちょうど回復時刻で1回復し、次は4時間後
        Dim r2 = Advance(2, baseTime, baseTime)
        check(r2.Life = 3 AndAlso r2.RecoveredCount = 1 AndAlso r2.NextRecoveryAt.Value = baseTime.AddHours(4), "advance-exact")

        ' 3. スリープで9時間経過: 3回復し、次回は元の予定+12時間(ずれが蓄積しない)
        Dim r3 = Advance(1, baseTime, baseTime.AddHours(9))
        check(r3.Life = 4 AndAlso r3.RecoveredCount = 3 AndAlso r3.NextRecoveryAt.Value = baseTime.AddHours(12), "advance-sleep-multi")

        ' 4. 長時間放置で満タン: 上限で止まり次回なし
        Dim r4 = Advance(0, baseTime, baseTime.AddDays(3))
        check(r4.Life = MaxLife AndAlso r4.RecoveredCount = 5 AndAlso r4.ReachedFull AndAlso Not r4.NextRecoveryAt.HasValue, "advance-full-cap")

        ' 5. 満タン状態では次回回復を持たない
        Dim r5 = Advance(5, baseTime, baseTime.AddHours(1))
        check(r5.Life = 5 AndAlso Not r5.NextRecoveryAt.HasValue AndAlso r5.RecoveredCount = 0, "advance-already-full")

        ' 6. 残り時間は負にならない
        check(Remaining(baseTime, baseTime.AddHours(1)) = TimeSpan.Zero, "remaining-clamp")
        check(Remaining(baseTime.AddMinutes(90), baseTime) = TimeSpan.FromMinutes(90), "remaining-normal")
        check(Remaining(Nothing, baseTime) = TimeSpan.Zero, "remaining-none")

        ' 7. 目標到達時刻: 現在2・次回17:30・目標5なら 17:30+8時間=翌01:30
        Dim reach = ReachAt(2, 5, baseTime)
        check(reach.HasValue AndAlso reach.Value = baseTime.AddHours(8), "reach-target5")
        ' 目標が次回回復そのものなら次回時刻
        check(ReachAt(4, 5, baseTime).Value = baseTime, "reach-next")
        ' 到達済み・回復待ちなしは Nothing
        check(Not ReachAt(5, 5, baseTime).HasValue, "reach-already")
        check(Not ReachAt(3, 3, baseTime).HasValue, "reach-equal")
        check(Not ReachAt(2, 5, Nothing).HasValue, "reach-no-schedule")

        ' 8. 停止中からの到達時刻: 残り30分・現在4・目標5なら30分後
        check(ReachAtFromPaused(4, 5, TimeSpan.FromMinutes(30), baseTime).Value = baseTime.AddMinutes(30), "reach-paused")

        ' 9. 満タンから消費: 4になり次回は4時間後
        Dim c1 = Consume(5, Nothing, baseTime)
        check(c1.Consumed AndAlso c1.Life = 4 AndAlso c1.NextRecoveryAt.Value = baseTime.AddHours(4), "consume-from-full")

        ' 10. 回復待ち途中で消費: 次回回復時刻は変わらない
        Dim c2 = Consume(3, baseTime.AddHours(2), baseTime)
        check(c2.Consumed AndAlso c2.Life = 2 AndAlso c2.NextRecoveryAt.Value = baseTime.AddHours(2), "consume-mid-wait")

        ' 11. ライフ0では消費できない
        Dim c3 = Consume(0, baseTime.AddHours(2), baseTime)
        check(Not c3.Consumed AndAlso c3.Life = 0, "consume-empty")

        ' 12. 消費前に回復が反映される(回復時刻を過ぎていれば増えてから減る)
        Dim c4 = Consume(4, baseTime.AddHours(-1), baseTime)
        check(c4.Consumed AndAlso c4.Life = 4 AndAlso c4.NextRecoveryAt.Value = baseTime.AddHours(4), "consume-after-recovery")

        ' 13. 通知モード判定
        check(ShouldNotify(NotifyEveryRecovery, 1, False), "notify-every")
        check(Not ShouldNotify(NotifyFullOnly, 1, False), "notify-full-only-skip")
        check(ShouldNotify(NotifyFullOnly, 1, True), "notify-full-only-fire")
        check(Not ShouldNotify(NotifyEveryRecovery, 0, False), "notify-none")

        ' 14. 残り時間表示(切り上げ)
        check(FormatRemaining(TimeSpan.FromSeconds(3661)) = "01:01:01", "format-hms")
        check(FormatRemaining(TimeSpan.FromSeconds(0.2)) = "00:00:01", "format-ceiling")
        check(FormatRemaining(TimeSpan.Zero) = "00:00:00", "format-zero")
        check(FormatRemaining(TimeSpan.FromHours(4)) = "04:00:00", "format-4h")

        ' 15. ミニ表示の位置・サイズ補正
        Dim b1 = ClampMiniBounds(-1, -1, 0, 0, 0, 0, 1920, 1040)
        check(b1.Width = 260 AndAlso b1.Height = 120 AndAlso b1.Left = 1920 - 260 - 16 AndAlso b1.Top = 16, "mini-default")
        Dim b2 = ClampMiniBounds(5000, 5000, 300, 150, 0, 0, 1920, 1040)
        check(b2.Left = 1920 - 300 AndAlso b2.Top = 1040 - 150, "mini-clamp-inside")
        Dim b3 = ClampMiniBounds(100, 100, 300, 150, 0, 0, 1920, 1040)
        check(b3.Left = 100 AndAlso b3.Top = 100 AndAlso b3.Width = 300 AndAlso b3.Height = 150, "mini-keep")

        Return failures
    End Function

    ''' <summary>自己テストの総件数(表示用)。</summary>
    Public Const SelfTestCount As Integer = 29

End Module
