Set shell = CreateObject("WScript.Shell")
Set files = CreateObject("Scripting.FileSystemObject")
folder = files.GetParentFolderName(WScript.ScriptFullName)
shell.Run Chr(34) & files.BuildPath(folder, "ai-control.exe") & Chr(34), 0, False
