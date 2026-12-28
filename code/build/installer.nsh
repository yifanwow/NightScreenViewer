; 安装向导的自定义部分，由 electron-builder 自动包含（模板在 node_modules/app-builder-lib/templates/nsis）。
; 快捷方式由这里创建和删除，package.json 里关掉了模板自带的。只为当前用户安装，不需要管理员权限。

!define RUN_KEY "Software\Microsoft\Windows\CurrentVersion\Run"
!define RUN_APPROVED_KEY "Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run"

; 跳过“为所有用户安装”的选择页
!macro customInstallMode
  StrCpy $isForceCurrentInstall "1"
!macroend

!ifndef BUILD_UNINSTALLER

!include nsDialogs.nsh
!include LogicLib.nsh
!include FileFunc.nsh

Var optionFolder ; 用户选的位置。返回上一页时模板会重置 $INSTDIR，所以另外记住
Var optionStartMenu
Var optionDesktop
Var optionAutoStart
Var hadAutoStart
Var folderField
Var startMenuBox
Var desktopBox
Var autoStartBox

!macro customHeader
  LangString optTitle 1033 "Installation options"
  LangString optTitle 2052 "安装选项"
  LangString optSubtitle 1033 "Choose where to install ${PRODUCT_NAME} and how to start it."
  LangString optSubtitle 2052 "选择 ${PRODUCT_NAME} 的安装位置和启动方式。"
  LangString optFolder 1033 "Install to"
  LangString optFolder 2052 "安装位置"
  LangString optBrowse 1033 "Browse..."
  LangString optBrowse 2052 "浏览..."
  LangString optStartMenu 1033 "Add to the Start menu"
  LangString optStartMenu 2052 "添加到开始菜单"
  LangString optDesktop 1033 "Create a desktop shortcut"
  LangString optDesktop 2052 "创建桌面快捷方式"
  LangString optAutoStart 1033 "Start with Windows (in the tray)"
  LangString optAutoStart 2052 "开机时自动启动（只在托盘显示）"
  LangString optNotEmpty 1033 "That folder already contains other files. ${PRODUCT_NAME} will be installed to:"
  LangString optNotEmpty 2052 "这个文件夹里已经有其他文件，将安装到："
  LangString optBadFolder 1033 "Cannot install to this folder. Please choose another one:"
  LangString optBadFolder 2052 "无法安装到这个文件夹，请换一个位置："
  !insertmacro optionsFunctions
!macroend

; 放在宏里，等模板定义好文件名等常量之后再展开
!macro optionsFunctions
; 卸载时会删除整个安装文件夹，所以绝不直接装进已经有其他文件的文件夹，而是在里面新建一个
Function useOwnFolder
  Push $0
  ${Do}
    StrCpy $0 $INSTDIR 1 -1
    ${If} $0 == "\"
      StrCpy $INSTDIR $INSTDIR -1
    ${EndIf}
    ${If} ${FileExists} "$INSTDIR\${APP_EXECUTABLE_FILENAME}"
    ${AndIf} ${FileExists} "$INSTDIR\${UNINSTALL_FILENAME}"
      ${Break} ; 已安装的旧版本
    ${EndIf}
    StrLen $0 $INSTDIR
    ${If} $0 > 2 ; 不是 D: 这样的盘符
      ${DirState} "$INSTDIR" $0
      ${If} $0 != 1
        ${Break} ; 不存在或是空的
      ${EndIf}
    ${EndIf}
    StrCpy $INSTDIR "$INSTDIR\${APP_FILENAME}"
  ${Loop}
  ClearErrors
  Pop $0
FunctionEnd

Function optionsPage
  ${If} ${isUpdated}
    Abort
  ${EndIf}
  ${If} $optionFolder != ""
    StrCpy $INSTDIR $optionFolder
  ${EndIf}
  !insertmacro MUI_HEADER_TEXT "$(optTitle)" "$(optSubtitle)"
  GetDlgItem $0 $HWNDPARENT 3 ; 这是第一页，没有上一页
  EnableWindow $0 0
  nsDialogs::Create 1018
  Pop $0

  ${NSD_CreateLabel} 0 4u 100% 10u "$(optFolder)"
  Pop $0
  ${NSD_CreateDirRequest} 0 17u 236u 13u "$INSTDIR"
  Pop $folderField
  ${NSD_CreateBrowseButton} 242u 16u 58u 15u "$(optBrowse)"
  Pop $0
  ${NSD_OnClick} $0 browseFolder

  ${NSD_CreateCheckbox} 0 48u 100% 12u "$(optStartMenu)"
  Pop $startMenuBox
  ${NSD_SetState} $startMenuBox $optionStartMenu
  ${NSD_CreateCheckbox} 0 66u 100% 12u "$(optDesktop)"
  Pop $desktopBox
  ${NSD_SetState} $desktopBox $optionDesktop
  ${NSD_CreateCheckbox} 0 84u 100% 12u "$(optAutoStart)"
  Pop $autoStartBox
  ${NSD_SetState} $autoStartBox $optionAutoStart

  nsDialogs::Show
FunctionEnd

Function browseFolder
  Pop $0
  ${NSD_GetText} $folderField $0
  nsDialogs::SelectFolderDialog "$(optFolder)" "$0"
  Pop $0
  ${If} $0 != "error"
    StrCpy $INSTDIR $0
    Call useOwnFolder
    ${NSD_SetText} $folderField $INSTDIR
  ${EndIf}
FunctionEnd

Function optionsPageLeave
  ${NSD_GetState} $startMenuBox $optionStartMenu
  ${NSD_GetState} $desktopBox $optionDesktop
  ${NSD_GetState} $autoStartBox $optionAutoStart
  ${NSD_GetText} $folderField $1

  ; 必须是完整路径：D:\... 或 \\server\share\...
  StrCpy $2 $1 2 1
  StrCpy $3 $1 2
  ${If} $2 != ":\"
  ${AndIf} $3 != "\\"
    MessageBox MB_OK|MB_ICONEXCLAMATION "$(optBadFolder)$\r$\n$1"
    Abort
  ${EndIf}

  StrCpy $INSTDIR $1
  Call useOwnFolder
  StrCpy $2 $INSTDIR
  StrCpy $3 "$2\"
  ${If} $1 != $2
  ${AndIf} $1 != $3
    ${NSD_SetText} $folderField $INSTDIR
    MessageBox MB_OKCANCEL|MB_ICONINFORMATION "$(optNotEmpty)$\r$\n$INSTDIR" IDOK +2
    Abort
  ${EndIf}

  ; 试写一下，例如 Program Files 需要管理员权限
  ClearErrors
  CreateDirectory "$INSTDIR"
  FileOpen $0 "$INSTDIR\.write-test" w
  ${If} ${Errors}
    RMDir "$INSTDIR"
    ClearErrors
    MessageBox MB_OK|MB_ICONEXCLAMATION "$(optBadFolder)$\r$\n$INSTDIR"
    Abort
  ${EndIf}
  FileClose $0
  Delete "$INSTDIR\.write-test"
  StrCpy $optionFolder $INSTDIR
FunctionEnd
!macroend

!macro customInit
  ${If} ${FileExists} "$INSTDIR\${APP_EXECUTABLE_FILENAME}"
    ; 升级：沿用现在的状态
    StrCpy $optionStartMenu 0
    StrCpy $optionDesktop 0
    ${If} ${FileExists} "$SMPROGRAMS\${SHORTCUT_NAME}.lnk"
      StrCpy $optionStartMenu 1
    ${EndIf}
    ${If} ${FileExists} "$DESKTOP\${SHORTCUT_NAME}.lnk"
      StrCpy $optionDesktop 1
    ${EndIf}
  ${Else}
    StrCpy $optionStartMenu 1
    StrCpy $optionDesktop 1
  ${EndIf}
  StrCpy $hadAutoStart 0
  ReadRegStr $0 HKCU "${RUN_KEY}" "${PRODUCT_NAME}"
  ${If} $0 != ""
    StrCpy $hadAutoStart 1
  ${EndIf}
  ClearErrors
  StrCpy $optionAutoStart $hadAutoStart

  StrCpy $optionFolder ""
  ${If} ${Silent}
    Call useOwnFolder
  ${EndIf}
!macroend

!macro customPageAfterChangeDir
  Page custom optionsPage optionsPageLeave
!macroend

!macro customInstall
  ${If} $optionStartMenu == 1
    CreateShortCut "$newStartMenuLink" "$appExe" "" "$appExe" 0 "" "" "${APP_DESCRIPTION}"
    WinShell::SetLnkAUMI "$newStartMenuLink" "${APP_ID}"
  ${ElseIf} ${FileExists} "$newStartMenuLink"
    WinShell::UninstShortcut "$newStartMenuLink"
    Delete "$newStartMenuLink"
  ${EndIf}

  ${If} $optionDesktop == 1
    CreateShortCut "$newDesktopLink" "$appExe" "" "$appExe" 0 "" "" "${APP_DESCRIPTION}"
    WinShell::SetLnkAUMI "$newDesktopLink" "${APP_ID}"
  ${ElseIf} ${FileExists} "$newDesktopLink"
    WinShell::UninstShortcut "$newDesktopLink"
    Delete "$newDesktopLink"
  ${EndIf}

  ${If} $optionAutoStart == 1
    WriteRegStr HKCU "${RUN_KEY}" "${PRODUCT_NAME}" '"$appExe" --hidden'
    ${If} $hadAutoStart == 0
      ; 新勾选的：清掉以前在任务管理器里“禁用”留下的记录。升级时不动，保留用户的选择
      DeleteRegValue HKCU "${RUN_APPROVED_KEY}" "${PRODUCT_NAME}"
    ${EndIf}
  ${Else}
    DeleteRegValue HKCU "${RUN_KEY}" "${PRODUCT_NAME}"
  ${EndIf}

  ; 模板为自动更新留的一份安装包（150 多 MB），本程序没有自动更新
  Delete "$LOCALAPPDATA\${APP_INSTALLER_STORE_FILE}"
  ClearErrors
  StrCpy $launchLink "$appExe"
  System::Call 'shell32::SHChangeNotify(i 0x8000000, i 0, i 0, i 0)' ; 刷新图标
!macroend

!endif

!macro customUnInstall
  ; 升级时旧版本也会走到这里，快捷方式和开机启动交给新版本处理
  ${IfNot} ${isUpdated}
    ${If} ${FileExists} "$newStartMenuLink"
      WinShell::UninstShortcut "$newStartMenuLink"
      Delete "$newStartMenuLink"
    ${EndIf}
    ${If} ${FileExists} "$newDesktopLink"
      WinShell::UninstShortcut "$newDesktopLink"
      Delete "$newDesktopLink"
    ${EndIf}
    DeleteRegValue HKCU "${RUN_KEY}" "${PRODUCT_NAME}"
    DeleteRegValue HKCU "${RUN_APPROVED_KEY}" "${PRODUCT_NAME}"
    ClearErrors
  ${EndIf}
!macroend
