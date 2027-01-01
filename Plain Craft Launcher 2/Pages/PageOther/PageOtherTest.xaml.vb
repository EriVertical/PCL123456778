Imports System.Runtime.InteropServices

Public Class PageOtherTest

    <DllImport("psapi.dll", SetLastError:=True)>
    Private Shared Function EmptyWorkingSet(hProcess As IntPtr) As Boolean
    End Function

    <DllImport("ntdll.dll")>
    Private Shared Function NtSetSystemInformation(SystemInformationClass As Integer, ByRef SystemInformation As Integer, SystemInformationLength As Integer) As Integer
    End Function

    <DllImport("advapi32.dll", SetLastError:=True)>
    Private Shared Function OpenProcessToken(ProcessHandle As IntPtr, DesiredAccess As UInteger, ByRef TokenHandle As IntPtr) As Boolean
    End Function

    <DllImport("advapi32.dll", SetLastError:=True, CharSet:=CharSet.Unicode)>
    Private Shared Function LookupPrivilegeValue(lpSystemName As String, lpName As String, ByRef lpLuid As LUID) As Boolean
    End Function

    <DllImport("advapi32.dll", SetLastError:=True)>
    Private Shared Function AdjustTokenPrivileges(TokenHandle As IntPtr, DisableAllPrivileges As Boolean, ByRef NewState As TOKEN_PRIVILEGES, BufferLength As UInteger, PreviousState As IntPtr, ReturnLength As IntPtr) As Boolean
    End Function

    <DllImport("kernel32.dll")>
    Private Shared Function GetCurrentProcess() As IntPtr
    End Function

    <DllImport("kernel32.dll", SetLastError:=True)>
    Private Shared Function CloseHandle(hObject As IntPtr) As Boolean
    End Function

    <StructLayout(LayoutKind.Sequential)>
    Private Structure LUID
        Public LowPart As UInteger
        Public HighPart As Integer
    End Structure

    <StructLayout(LayoutKind.Sequential)>
    Private Structure LUID_AND_ATTRIBUTES
        Public Luid As LUID
        Public Attributes As UInteger
    End Structure

    <StructLayout(LayoutKind.Sequential)>
    Private Structure TOKEN_PRIVILEGES
        Public PrivilegeCount As UInteger
        Public Privileges As LUID_AND_ATTRIBUTES
    End Structure

    Private Const TOKEN_ADJUST_PRIVILEGES As UInteger = &H20UI
    Private Const TOKEN_QUERY As UInteger = &H8UI
    Private Const SE_PRIVILEGE_ENABLED As UInteger = &H2UI
    Private Const SystemMemoryListInformation As Integer = 80
    Private Const MemoryPurgeStandbyList As Integer = 4

    Public Shared Sub StartCustomDownload(Url As String, FileName As String, Optional Folder As String = Nothing)
        Hint("为便于维护，开源内容中不包含百宝箱功能……")
    End Sub
    Public Shared Sub Jrrp()
        Hint("为便于维护，开源内容中不包含百宝箱功能……")
    End Sub
    Public Shared Sub RubbishClear()
        Hint("为便于维护，开源内容中不包含百宝箱功能……")
    End Sub
    Public Shared Sub MemoryOptimize(ShowHint As Boolean)
        If WindowsUtils.HasAdminRole() Then
            MemoryOptimizeInternal(ShowHint)
            Return
        End If
        ' 非管理员运行时，按需提权调用自身 --memory 参数执行清理（与官方 PCL 一致，不要求启动即管理员）
        Try
            If ShowHint Then Hint("正在请求管理员权限以进行内存优化…")
            Dim Psi As New ProcessStartInfo With {
                .FileName = Process.GetCurrentProcess().MainModule.FileName,
                .Arguments = "--memory",
                .UseShellExecute = True,
                .Verb = "runas"
            }
            Using Proc As Process = Process.Start(Psi)
                If Proc Is Nothing Then Return
                Proc.WaitForExit()
                If Proc.ExitCode < 0 Then
                    Logger.Warn($"[内存优化] 提权进程返回失败代码：{Proc.ExitCode}")
                    If ShowHint Then Hint("内存优化失败！", HintType.Red)
                Else
                    Dim FreedMb As Double = Proc.ExitCode / 1024.0
                    Logger.Info($"[内存优化] 提权清理完成，释放约 {FreedMb:F0} MB")
                    If ShowHint Then Hint($"内存优化完成！释放约 {FreedMb:F0} MB", HintType.Finish)
                End If
            End Using
        Catch ex As System.ComponentModel.Win32Exception When ex.NativeErrorCode = 1223
            ' 用户在 UAC 弹窗点击了“否”
            Logger.Info("[内存优化] 用户取消了管理员权限请求")
            If ShowHint Then Hint("已取消管理员授权，跳过内存优化。")
        Catch ex As Exception
            Logger.Warn(ex, "[内存优化] 启动提权清理失败")
            If ShowHint Then Hint($"内存优化失败：{ex.Message}", HintType.Red)
        End Try
    End Sub
    Public Shared Sub MemoryOptimizeInternal(ShowHint As Boolean)
        Try
            If ShowHint Then Hint("正在进行内存优化…")
            Dim BeforeBytes As ULong = My.Computer.Info.AvailablePhysicalMemory

            ' 1. 回收当前 PCL 进程托管内存
            GC.Collect()
            GC.WaitForPendingFinalizers()
            GC.Collect()

            ' 2. 修剪所有可访问进程的工作集（无需管理员权限）
            Dim TrimmedCount As Integer = 0
            For Each Proc As Process In Process.GetProcesses()
                Try
                    If Proc.HasExited Then Continue For
                    If EmptyWorkingSet(Proc.Handle) Then TrimmedCount += 1
                Catch
                    ' 跳过无权限访问的系统或受保护进程
                Finally
                    Try
                        Proc.Dispose()
                    Catch
                    End Try
                End Try
            Next

            ' 3. 若当前以管理员权限运行，额外清理 Windows 备用内存列表（Standby List）
            Dim PurgedStandby As Boolean = False
            If WindowsUtils.HasAdminRole() Then
                PurgedStandby = TryPurgeStandbyList()
            End If

            Dim AfterBytes As ULong = My.Computer.Info.AvailablePhysicalMemory
            Dim FreedMb As Double = Math.Max(0, (CDbl(AfterBytes) - CDbl(BeforeBytes)) / 1024.0 / 1024.0)
            Dim ModeText As String = If(PurgedStandby, "工作集 + 备用内存", "进程工作集（非管理员模式）")
            Logger.Info($"[内存优化] 完成（{ModeText}，已修剪 {TrimmedCount} 个进程，释放约 {FreedMb:F0} MB）")
            If ShowHint Then
                Hint($"内存优化完成！释放约 {FreedMb:F0} MB（{ModeText}）", HintType.Finish)
            End If
        Catch ex As Exception
            Logger.Warn(ex, "[内存优化] 执行失败")
            If ShowHint Then Hint($"内存优化失败：{ex.Message}", HintType.Red)
        End Try
    End Sub
    Private Shared Function TryPurgeStandbyList() As Boolean
        Dim TokenHandle As IntPtr = IntPtr.Zero
        Try
            If Not OpenProcessToken(GetCurrentProcess(), TOKEN_ADJUST_PRIVILEGES Or TOKEN_QUERY, TokenHandle) Then Return False
            Dim TargetLuid As New LUID
            If Not LookupPrivilegeValue(Nothing, "SeProfileSingleProcessPrivilege", TargetLuid) Then Return False
            Dim Priv As New TOKEN_PRIVILEGES With {
                .PrivilegeCount = 1UI,
                .Privileges = New LUID_AND_ATTRIBUTES With {
                    .Luid = TargetLuid,
                    .Attributes = SE_PRIVILEGE_ENABLED
                }
            }
            If Not AdjustTokenPrivileges(TokenHandle, False, Priv, 0UI, IntPtr.Zero, IntPtr.Zero) Then Return False
            Dim Command As Integer = MemoryPurgeStandbyList
            Dim Status As Integer = NtSetSystemInformation(SystemMemoryListInformation, Command, Marshal.SizeOf(Command))
            Return Status = 0
        Catch
            Return False
        Finally
            If TokenHandle <> IntPtr.Zero Then CloseHandle(TokenHandle)
        End Try
    End Function
    Public Shared Function GetRandomCave() As String
        Return "为便于维护，开源内容中不包含百宝箱功能……"
    End Function
    Public Shared Function GetRandomHint() As String
        Return "为便于维护，开源内容中不包含百宝箱功能……"
    End Function
    Public Shared Function GetRandomPresetHint() As String
        Return "为便于维护，开源内容中不包含百宝箱功能……"
    End Function

End Class
