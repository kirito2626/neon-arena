# Neon Arena Launcher

Лаунчер для Windows: сам проверяет обновления, скачивает архив игры, проверяет SHA-256,
атомарно устанавливает новую версию и запускает игру. Написан на C# (WinForms, .NET Framework 4.x,
ничего устанавливать пользователю не нужно).

## Где скачать

- Лаунчер (Windows, zip): https://github.com/kirito2626/neon-arena/releases/latest/download/NeonLauncher.zip
- Страница релизов: https://github.com/kirito2626/neon-arena/releases
- Исходники: https://github.com/kirito2626/neon-arena

Распакуйте `NeonLauncher.zip` в любую папку и запустите `NeonLauncher.exe` — он скачает
и установит последнюю версию игры из GitHub Releases, а при следующих запусках будет
сам проверять обновления. Адрес обновлений уже прописан: лаунчер всегда смотрит на
последний релиз (`.../releases/latest/download/manifest.json`).

## Что лежит в папке

```
Launcher/
  bin/NeonLauncher.exe          окно лаунчера (Windows)
  bin/neon-launcher-cli.exe     консольный режим для скриптов и автотестов
  bin/launcher.config.json      адрес сервера обновлений и аргументы запуска игры
  src/                          исходники (LauncherCore.cs, LauncherForm.cs, Program.cs, CliRunner.cs)
  scripts/build-launcher.ps1    собрать exe из исходников
  scripts/pack-release.ps1      упаковать сборку игры в zip + manifest.json с SHA-256
  scripts/pack-launcher.ps1     упаковать готовый дистрибутив лаунчера
  scripts/publish-release.ps1   опубликовать релиз на GitHub Releases (GitHub REST API, токен из git-кред или GITHUB_TOKEN)
  scripts/serve-updates.ps1     локальный HTTP-сервер для проверки обновлений
  neon.ico                      иконка лаунчера
```

## Как это работает

1. Лаунчер читает `launcher.config.json` (рядом с exe) и загружает `manifest.json` с сервера.
2. Сравнивает версию в манифесте с установленной (`%LOCALAPPDATA%\NeonArenaLauncher\install.json`).
3. Если версия новее (или игра ещё не установлена) — скачивает `url` из манифеста во временную папку,
   сверяет `sha256` и размер, распаковывает и подменяет папку `Game` целиком.
4. Запускает `NeonArena.exe` из установленной папки.

Формат `manifest.json`:

```json
{
  "version": "1.1.0",
  "releasedAt": "2026-12-31",
  "notes": "Что нового…",
  "url": "https://github.com/kirito2626/neon-arena/releases/download/v1.1.0/NeonArena-1.1.0.zip",
  "sha256": "e63b6e0f9db3ffb665c7384a056108c02e94f1d8ec07084da8bf860b67a9b6a9",
  "size": 33911179,
  "executable": "NeonArena.exe"
}
```

`url` может быть и абсолютным, и относительным (тогда считается от адреса манифеста).

## Проверка у себя (без публикации в интернет)

Из корня проекта `E:\game`:

```powershell
# 1. Собрать игру (Unity) — если меняли код игры
Unity.exe -batchmode -quit -nographics -projectPath E:\game -executeMethod BuildGame.SetupAndBuild -logFile E:\game-build.log

# 2. Упаковать релиз (zip + manifest.json в E:\game\Release)
powershell -ExecutionPolicy Bypass -File Launcher\scripts\pack-release.ps1 -Version 1.1.0 -Notes "Что нового" -BaseUrl "http://127.0.0.1:8765/"

# 3. Запустить локальный сервер обновлений (отдельное окно, Ctrl+C — остановить)
powershell -ExecutionPolicy Bypass -File Launcher\scripts\serve-updates.ps1 -Port 8765

# 4. Запустить лаунчер
Launcher\bin\NeonLauncher.exe
```

Консольная проверка без окна:

```powershell
Launcher\bin\neon-launcher-cli.exe -manifest http://127.0.0.1:8765/manifest.json -data-dir E:\temp\neon-test -check
# 0 — актуально, 2 — есть обновление, 1 — ошибка
Launcher\bin\neon-launcher-cli.exe -manifest http://127.0.0.1:8765/manifest.json -data-dir E:\temp\neon-test      # скачать и установить
```

## Публикация в интернет (GitHub Releases)

Репозиторий: `kirito2626/neon-arena` (публичный). Скрипт публикации использует GitHub REST API;
токен берётся из переменной `GITHUB_TOKEN`, из `gh auth token` (если установлен GitHub CLI)
или из сохранённых git-кред (Git Credential Manager).

```powershell
# выпустить новую версию игры на GitHub
powershell -ExecutionPolicy Bypass -File Launcher\scripts\publish-release.ps1 -Version 1.2.0 -Notes "Что нового"

# приложить к релизу дистрибутив лаунчера (одним из способов)
powershell -ExecutionPolicy Bypass -File Launcher\scripts\publish-release.ps1 -Version 1.2.0 -NoPack -ExtraAssets "Release\NeonLauncher.zip"
gh release upload v1.2.0 Release\NeonLauncher.zip --clobber
```

Скрипт упакует архив с `url` на этот релиз, создаст тег `v1.2.0`, загрузит `NeonArena-<версия>.zip`
и `manifest.json`. Лаунчер у игроков настроен на постоянный адрес
`https://github.com/kirito2626/neon-arena/releases/latest/download/manifest.json` — он всегда указывает
на последний выпущенный релиз, поэтому **адрес в лаунчере менять не нужно**: после публикации новой
версии она автоматически появится у всех игроков как обновление.

К релизу приложен и сам лаунчер: `https://github.com/kirito2626/neon-arena/releases/latest/download/NeonLauncher.zip`.

> GitHub отдаёт `releases/latest` только для опубликованных (не черновых) релизов; если релиз создан
> как draft, `latest/download/...` вернёт 404 до его публикации. Ссылки GitHub Releases требуют
> публичного репозитория — иначе авторизацию.

## Сборка лаунчера из исходников

```powershell
powershell -ExecutionPolicy Bypass -File Launcher\scripts\build-launcher.ps1
```

Используется компилятор C# из .NET Framework 4.x (`%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe`),
который есть в Windows по умолчанию.

## Где хранятся данные

- Установленная игра: `%LOCALAPPDATA%\NeonArenaLauncher\Game`
- Версия и дата установки: `%LOCALAPPDATA%\NeonArenaLauncher\install.json`
- Лог лаунчера: `%LOCALAPPDATA%\NeonArenaLauncher\launcher.log`
- Временная загрузка: `%LOCALAPPDATA%\NeonArenaLauncher\tmp` (очищается после установки)
- Настройки: `launcher.config.json` рядом с `NeonLauncher.exe` (адрес сервера и аргументы игры)

## Что проверено автотестами

- установка с нуля версии 1.1.0 через HTTP;
- обновление 1.0.0 → 1.1.0 поверх установленной версии;
- повторная проверка после установки: «актуально», код 0;
- архив с неверной контрольной суммой отклоняется, установленная версия остаётся нетронутой;
- недоступный сервер и ответ 404 дают понятную ошибку;
- установка не идёт, пока игра запущена;
- установленная лаунчером игра проходит встроенный `-autotest` (PASS, 7 скриншотов).
