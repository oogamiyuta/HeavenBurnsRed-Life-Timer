Option Strict On
Option Explicit On

Namespace My

    'このクラスでは、設定クラスでの特定のイベントを処理できます。
    ' SettingChanging イベントは、設定値が変更される前に発生します。
    ' PropertyChanged イベントは、設定値が変更された後に発生します。
    ' SettingsLoaded イベントは、設定値が読み込まれた後に発生します。
    ' SettingsSaving イベントは、設定値が保存される前に発生します。
    <Global.System.Runtime.CompilerServices.CompilerGeneratedAttribute()>
    <Global.System.CodeDom.Compiler.GeneratedCodeAttribute("Microsoft.VisualStudio.Editors.SettingsDesigner.SettingsSingleFileGenerator", "11.0.0.0")>
    Partial Friend NotInheritable Class MySettings
        Inherits Global.System.Configuration.ApplicationSettingsBase

        Private Shared defaultInstance As MySettings = CType(Global.System.Configuration.ApplicationSettingsBase.Synchronized(New MySettings()), MySettings)

        Public Shared ReadOnly Property [Default]() As MySettings
            Get
                Return defaultInstance
            End Get
        End Property


        <Global.System.Configuration.UserScopedSettingAttribute()>
        <Global.System.Diagnostics.DebuggerNonUserCodeAttribute()>
        <Global.System.Configuration.DefaultSettingValueAttribute("False")>
        Public Property HasSavedState() As Boolean
            Get
                Return CType(Me("HasSavedState"), Boolean)
            End Get
            Set(value As Boolean)
                Me("HasSavedState") = value
            End Set
        End Property


        <Global.System.Configuration.UserScopedSettingAttribute()>
        <Global.System.Diagnostics.DebuggerNonUserCodeAttribute()>
        <Global.System.Configuration.DefaultSettingValueAttribute("0")>
        Public Property CurrentLife() As Integer
            Get
                Return CType(Me("CurrentLife"), Integer)
            End Get
            Set(value As Integer)
                Me("CurrentLife") = value
            End Set
        End Property


        <Global.System.Configuration.UserScopedSettingAttribute()>
        <Global.System.Diagnostics.DebuggerNonUserCodeAttribute()>
        <Global.System.Configuration.DefaultSettingValueAttribute("0001-01-01T00:00:00")>
        Public Property NextRecoveryAt() As DateTime
            Get
                Return CType(Me("NextRecoveryAt"), DateTime)
            End Get
            Set(value As DateTime)
                Me("NextRecoveryAt") = value
            End Set
        End Property


        <Global.System.Configuration.UserScopedSettingAttribute()>
        <Global.System.Diagnostics.DebuggerNonUserCodeAttribute()>
        <Global.System.Configuration.DefaultSettingValueAttribute("False")>
        Public Property IsRunning() As Boolean
            Get
                Return CType(Me("IsRunning"), Boolean)
            End Get
            Set(value As Boolean)
                Me("IsRunning") = value
            End Set
        End Property


        <Global.System.Configuration.UserScopedSettingAttribute()>
        <Global.System.Diagnostics.DebuggerNonUserCodeAttribute()>
        <Global.System.Configuration.DefaultSettingValueAttribute("0")>
        Public Property PausedRemainingSeconds() As Double
            Get
                Return CType(Me("PausedRemainingSeconds"), Double)
            End Get
            Set(value As Double)
                Me("PausedRemainingSeconds") = value
            End Set
        End Property


        <Global.System.Configuration.UserScopedSettingAttribute()>
        <Global.System.Diagnostics.DebuggerNonUserCodeAttribute()>
        <Global.System.Configuration.DefaultSettingValueAttribute("5")>
        Public Property TargetLife() As Integer
            Get
                Return CType(Me("TargetLife"), Integer)
            End Get
            Set(value As Integer)
                Me("TargetLife") = value
            End Set
        End Property


        <Global.System.Configuration.UserScopedSettingAttribute()>
        <Global.System.Diagnostics.DebuggerNonUserCodeAttribute()>
        <Global.System.Configuration.DefaultSettingValueAttribute("0")>
        Public Property NotifyMode() As Integer
            Get
                Return CType(Me("NotifyMode"), Integer)
            End Get
            Set(value As Integer)
                Me("NotifyMode") = value
            End Set
        End Property


        <Global.System.Configuration.UserScopedSettingAttribute()>
        <Global.System.Diagnostics.DebuggerNonUserCodeAttribute()>
        <Global.System.Configuration.DefaultSettingValueAttribute("True")>
        Public Property VoiceEnabled() As Boolean
            Get
                Return CType(Me("VoiceEnabled"), Boolean)
            End Get
            Set(value As Boolean)
                Me("VoiceEnabled") = value
            End Set
        End Property


        <Global.System.Configuration.UserScopedSettingAttribute()>
        <Global.System.Diagnostics.DebuggerNonUserCodeAttribute()>
        <Global.System.Configuration.DefaultSettingValueAttribute("-1")>
        Public Property MiniLeft() As Integer
            Get
                Return CType(Me("MiniLeft"), Integer)
            End Get
            Set(value As Integer)
                Me("MiniLeft") = value
            End Set
        End Property


        <Global.System.Configuration.UserScopedSettingAttribute()>
        <Global.System.Diagnostics.DebuggerNonUserCodeAttribute()>
        <Global.System.Configuration.DefaultSettingValueAttribute("-1")>
        Public Property MiniTop() As Integer
            Get
                Return CType(Me("MiniTop"), Integer)
            End Get
            Set(value As Integer)
                Me("MiniTop") = value
            End Set
        End Property


        <Global.System.Configuration.UserScopedSettingAttribute()>
        <Global.System.Diagnostics.DebuggerNonUserCodeAttribute()>
        <Global.System.Configuration.DefaultSettingValueAttribute("260")>
        Public Property MiniWidth() As Integer
            Get
                Return CType(Me("MiniWidth"), Integer)
            End Get
            Set(value As Integer)
                Me("MiniWidth") = value
            End Set
        End Property


        <Global.System.Configuration.UserScopedSettingAttribute()>
        <Global.System.Diagnostics.DebuggerNonUserCodeAttribute()>
        <Global.System.Configuration.DefaultSettingValueAttribute("120")>
        Public Property MiniHeight() As Integer
            Get
                Return CType(Me("MiniHeight"), Integer)
            End Get
            Set(value As Integer)
                Me("MiniHeight") = value
            End Set
        End Property

    End Class

    <Global.Microsoft.VisualBasic.HideModuleNameAttribute()>
    <Global.System.Diagnostics.DebuggerNonUserCodeAttribute()>
    <Global.System.Runtime.CompilerServices.CompilerGeneratedAttribute()>
    Friend Module MySettingsProperty

        <Global.System.ComponentModel.Design.HelpKeywordAttribute("My.Settings")>
        Friend ReadOnly Property Settings() As Global.ヘブバンライフタイマー.My.MySettings
            Get
                Return Global.ヘブバンライフタイマー.My.MySettings.Default
            End Get
        End Property
    End Module
End Namespace
