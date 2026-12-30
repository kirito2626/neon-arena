# Неоновая Арена

Неоновый арена-шутер сверху, сделанный с нуля в Unity 6000.4.7f1. Вся графика, звук и музыка
генерируются кодом — внешних ассетов нет.

## Запуск

- Готовая Windows-сборка: `Build/NeonArena.exe`.
- Открыть проект в редакторе: Unity Hub → Add project from disk → папка `E:\game`, затем открыть сцену
  `Assets/Scenes/Main.unity` и нажать Play (или пункт меню «Неоновая Арена → Открыть сцену»).
- Пересобрать сцену и Windows-билд из консоли:
  `Unity.exe -batchmode -quit -nographics -projectPath E:\game -executeMethod BuildGame.SetupAndBuild -logFile E:\game-build.log`
  (если запускаете из DSH, предварительно уберите переменную окружения `ELECTRON_RUN_AS_NODE`,
  иначе Unity Hub/редактор стартуют как Node.js и падают).

## Управление

| Действие | Клавиши |
|---|---|
| Движение | WASD или стрелки |
| Прицел | мышь |
| Огонь | левая кнопка мыши (удерживать) |
| Рывок (неуязвимость на время рывка) | ПРОБЕЛ, левый/правый SHIFT |
| Пауза | ESC или P |
| Звук вкл/выкл | M |
| Старт / рестарт | ENTER или ПРОБЕЛ |

## Правила

- Волны врагов идут бесконечно и становятся сложнее: каждые 4 волны появляются танки,
  со 3-й — стрелки (оранжевые), с 5-й — делящиеся (фиолетовые, распадаются на трёх мелких).
- Убийства подряд поддерживают комбо: множитель к очкам растёт до x3.0 (сбрасывается через 2.6 с без убийств или при получении урона).
- За зачистку волны начисляется бонус, каждая чётная волна оставляет аптечку.
- Бонусы: зелёный — +25 здоровья, жёлтый — скорострельность на 7 с, оранжевый — импульс
  (уничтожает всех врагов в небольшом радиусе и чистит вражеские пули).
- HP 100. При нуле — экран поражения со счётом, рекорд хранится в PlayerPrefs.
- Рекорд и громкость сохраняются между запусками.

## Структура проекта

```
Assets/
  Scenes/Main.unity          сцена с камерой и GameBootstrap
  Scripts/
    GameBootstrap.cs         точка входа, создаёт GameManager и HUD
    GameManager.cs           состояние игры, волны, враги, пули, бонусы, эффекты, звук
    PlayerController.cs      движение, прицел, огонь, рывок, неуязвимость
    Enemy.cs                 пять типов врагов и их поведение
    Hud.cs                   меню, HUD, пауза, экран поражения (IMGUI)
    NeonAudio.cs             процедурная генерация звуков и музыки
    AutoTest.cs              автотест по аргументу -autotest
  Resources/Shaders/         NeonSolid, NeonAdditive, NeonUnlit
  Editor/BuildGame.cs        создание сцены, PlayerSettings, сборка Windows
Build/                       готовая Windows-сборка
Build/Shots/                 скриншоты и report.txt из автотеста
```

## Лаунчер и обновления

Репозиторий на GitHub: https://github.com/kirito2626/neon-arena
Релизы и автообновления: https://github.com/kirito2626/neon-arena/releases

В папке `Launcher/` лежит отдельная программа **NeonLauncher.exe**: проверяет обновления на GitHub,
скачивает новую версию игры, сверяет SHA-256, устанавливает её и запускает игру.
Готовый дистрибутив лаунчера — https://github.com/kirito2626/neon-arena/releases/latest/download/NeonLauncher.zip
(и локально `Release/NeonLauncher.zip`). Лаунчер настроен на постоянный адрес
`https://github.com/kirito2626/neon-arena/releases/latest/download/manifest.json`, поэтому новые
релизы подхватываются автоматически. Подробности и публикация — в `Launcher/README.md`.

Выпустить обновление:

```powershell
powershell -File Launcher\scripts\publish-release.ps1 -Version 1.2.0 -Notes "Что нового"
```

## Автотест

`Build\NeonArena.exe -autotest -screen-fullscreen 0 -screen-width 1600 -screen-height 900 -logFile E:\game\player.log`

Прогоняет меню, бой до 4-й волны, бонусы, паузу, поражение, возврат в меню и рестарт,
сохраняет 7 скриншотов и `report.txt` в `Build/Shots`. Последняя строка отчёта — `AUTOTEST_RESULT PASS`.
