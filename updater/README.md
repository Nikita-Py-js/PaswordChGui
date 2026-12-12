# Автообновление PaswordChGui

## Установка на сервере

Поддерживается одна копия `C:\Program Files\PaswordCh\PaswordChGui.exe`. Служба, настройки и CSV не обновляются. Нужны Windows PowerShell 5.1, .NET Framework 4.8 и разрешение на запуск локальных сценариев по политике сервера. У SYSTEM должен быть доступ по HTTPS к GitHub Releases и хостам загрузки. Не предоставляйте обычным пользователям запись в каталоги программы и обновлятора.

1. Перенесите подготовленный на компьютере издателя каталог Server на сервер по доверенному каналу. Если используете PaswordChGui-Server.zip из [релиза](https://github.com/Nikita-Py-js/PaswordChGui/releases/latest), перед распаковкой сверьте SHA-256 архива с полученным от издателя независимо от GitHub. Защита обновлений зависит от подлинности первой установки.
2. В 64-разрядной Windows PowerShell от администратора откройте распакованный каталог со сценариями и выполните:

```powershell
.\Install-GuiUpdate.ps1
```

3. Планировщик создаст задание PaswordChGui-Update от SYSTEM. Первый запуск через две минуты, затем каждый час. При открытом GUI в любом сеансе проверка откладывается до следующего запуска. Принудительного закрытия нет. Для немедленной проверки после выхода всех пользователей из GUI:

```powershell
Start-ScheduledTask -TaskName PaswordChGui-Update
Get-ScheduledTaskInfo -TaskName PaswordChGui-Update
Get-Content "$env:ProgramFiles\PaswordChGuiUpdater\update.log" -Encoding UTF8 -Tail 10
```

Проверка без замены из повышенной консоли:

```powershell
& "$env:ProgramFiles\PaswordChGuiUpdater\Update-Gui.ps1" -CheckOnly
```

Когда GUI закрыт, задание загружает PaswordChGui.update целиком из последнего стабильного релиза, проверяет подпись RSA-PSS/SHA-256 закреплённым открытым ключом и сравнивает версии сборок. Устанавливается только более новая версия. Пакет подписан отдельно от EXE, это не подпись Authenticode. При недоступности сети и ошибках подписи установленная программа не изменяется. Сценарий и ключ не обновляются автоматически.

## Откат

Отключите задачу, дождитесь завершения текущего запуска и закройте GUI во всех сеансах. Для восстановления предыдущей версии из резервной копии:

```powershell
Disable-ScheduledTask -TaskName PaswordChGui-Update
# После завершения текущего запуска
Copy-Item -LiteralPath "$env:ProgramFiles\PaswordChGuiUpdater\PaswordChGui.previous" -Destination "$env:ProgramFiles\PaswordCh\PaswordChGui.exe" -Force
```

Снова включите задачу после публикации исправления. Для удаления задания используйте `.\Install-GuiUpdate.ps1 -Remove` из исходного комплекта. Журнал и резервная копия сохраняются.

## Выпуск обновления

На компьютере издателя используйте исходный профиль Windows с ключом CNG PaswordChGui.Release.v1. Закрытый ключ неэкспортируемый. При утрате профиля потребуется создать новый ключ и вручную переустановить доверенный комплект на каждом сервере. Параметр -InitializeKey нужен только при первом создании ключа.

1. Увеличьте AssemblyVersion и AssemblyFileVersion в Properties/AssemblyInfo.cs проекта до одинаковой версии X.Y.Z.0.
2. Из корня репозитория запустите `.\updater\New-GuiRelease.ps1`. Для локальной проверки выполните `.\updater\Test-GuiUpdate.ps1 -PreviousExe <путь-к-старой-копии-EXE> -ReleaseDirectory .\releases\vX.Y.Z`.
3. Создайте релиз с тегом vX.Y.Z на соответствующем коммите. Приложите файлы PaswordChGui.update, PaswordChGui.exe и PaswordChGui-Server.zip из releases\vX.Y.Z. Проверьте вложения до публикации и назначьте релиз последним стабильным (Latest). Один только git push не обновляет серверы.
