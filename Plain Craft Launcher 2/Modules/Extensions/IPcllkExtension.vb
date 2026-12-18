Imports System.Windows

''' <summary>
''' PCLLK 社区扩展公开契约接口（供声明式扩展与第三方 .NET DLL 扩展共用）。
''' </summary>
Public Class ExtensionResourceItem
    Public Property Title As String = ""
    Public Property Description As String = ""
    Public Property DownloadUrl As String = ""
    Public Property ProjectUrl As String = ""
    Public Property Category As String = "通用资源"
    Public Property VersionText As String = ""
    Public Property SuggestedFileName As String = ""
    Public Property SourceName As String = ""
End Class

Public Interface IPcllkExtensionHost
    Sub ShowHint(Message As String, Optional IsError As Boolean = False)
    Sub RegisterDownloadItem(ExtensionId As String, Item As ExtensionResourceItem)
    Sub RegisterUiCard(ExtensionId As String, Title As String, Content As UIElement)
    Sub RegisterCustomPage(ExtensionId As String, PageTitle As String, Content As UIElement)
    Sub StartDownload(Title As String, Url As String, Optional SuggestedFileName As String = "")
    Sub NavigateToPage(PageKey As String)
    Sub CopyToClipboard(Text As String)
    Sub PublishEvent(Topic As String, Payload As String)
    Function GetSelectedInstancePath() As String
    Sub OpenUrl(Url As String)
    Sub SetModMirrorHost(Host As String)
End Interface

Public Interface IPcllkExtension
    ReadOnly Property Id As String
    ReadOnly Property Name As String
    ReadOnly Property Version As String
    ReadOnly Property Author As String
    ReadOnly Property Description As String

    Sub OnLoad(Host As IPcllkExtensionHost)
    Sub OnUnload()
    Function CreateCustomPanel() As UIElement
    Function SearchDownloadResources(Query As String) As List(Of ExtensionResourceItem)
End Interface
