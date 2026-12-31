# Разработка

[Документация](../README.md) → Разработка · [Процесс SDD](workflow.md) · [Воспроизведение](replays.md)

[Правила для текстов, имён в коде и тестов](writing.md) ·
[Граф проектов и схемы C4](architecture.md) · [Принятые решения](decisions.md) ·
[Запуск для двух игроков](../player/network.md) · [Поставка](publishing.md) ·
[Ежедневные экспедиции и сервер рейтинга](expeditions.md)

Команды запускайте из корня решения. Для сборки игры из исходников нужен
.NET SDK 11. Версию выбирает [global.json](../../global.json). При первой сборке NuGet
восстанавливает [зависимости решения](../../Directory.Packages.props),
в том числе `Microsoft.EntityFrameworkCore.Sqlite` 11.0.1.
[Однофайловая поставка](publishing.md) включает SQLite для целевой платформы.

```sh
dotnet build BossOfTheDungeons.sln -c Release
dotnet test -c Release
dotnet format BossOfTheDungeons.sln --verify-no-changes
git diff --check
```

Запустите Docker с поддержкой Linux-контейнеров перед полным прогоном.
Он нужен только `Backend.Tests`, чтобы запустить временный PostgreSQL.
Остальные проекты можно проверить отдельно.

## Независимые наборы тестов

| Проект | Что можно проверить отдельно |
| --- | --- |
| [Domain.Tests](../../tests/BossOfTheDungeons.Domain.Tests) | Правила и граничные случаи боя, походов и снаряжения без сервера и базы данных |
| [Tests](../../tests/BossOfTheDungeons.Tests) | Зависимости проектов, сохранения, управление в обоих клиентах, сетевые сценарии и ссылки в документации |
| [Simulation.Tests](../../tests/BossOfTheDungeons.Simulation.Tests) | Длинные серии боёв и сравнение сборок без клиентского или серверного проекта |
| [Backend.Tests](../../tests/BossOfTheDungeons.Backend.Tests) | HTTP, очередь, общее здоровье, рейтинг и конкурирующие транзакции на PostgreSQL |
| [TestSupport](../../tests/BossOfTheDungeons.TestSupport) | Общие персонажи, тестовые бои и боты. Библиотека для трёх наборов |

```sh
dotnet test --project tests/BossOfTheDungeons.Domain.Tests -c Release
dotnet test --project tests/BossOfTheDungeons.Tests -c Release
dotnet test --project tests/BossOfTheDungeons.Simulation.Tests -c Release
dotnet test --project tests/BossOfTheDungeons.Backend.Tests -c Release
dotnet test --project tests/BossOfTheDungeons.Tests -c Release --filter-namespace BossOfTheDungeons.Tests.Architecture
```

Для фильтра по классу укажите проект с нужным тестом. Иначе Microsoft.Testing.Platform
может завершить остальные модули с кодом 8 при пустой выборке. [CI](../../.github/workflows/verify.yml)
разделяет прогоны, проверяет сборку на Windows и Linux, форматирование,
зависимости и запуск опубликованных служб на Linux. Серии полных походов
для отрядов и всех сборок с кузней и без неё выполняются в задании
`Campaigns`. Остальные классы автоматически попадают в `Simulations`.
Сервер Дозора проверяется в Testcontainers и затем из архива с Compose.

## Запись боя

[Проверки двух клиентов](../design/roadmap.md) · [Формат файла](replays.md#запись-одного-боя)

```sh
dotnet test --project tests/BossOfTheDungeons.Tests -c Release --filter-class BossOfTheDungeons.Tests.Persistence.BattleRecordingTests BossOfTheDungeons.Tests.Desktop.BattleRecordingTests BossOfTheDungeons.Tests.Interface.BattleRecordingCommandTests
```

## Проверка сетевого режима

[Публикация одним файлом и проверка ретранслятора](publishing.md) ·
[Безопасная передача и восстановление](handoff.md)

```sh
dotnet test --project tests/BossOfTheDungeons.Tests -c Release --filter-namespace BossOfTheDungeons.Tests.Network
dotnet test --project tests/BossOfTheDungeons.Tests -c Release --filter-class BossOfTheDungeons.Tests.Persistence.NetworkJournalTests
```

Тесты открывают временные локальные порты на loopback. Проверка двух
процессов использует отдельный файл SQLite во временном каталоге.

## Правила отряда

[PartyLobby](../../src/BossOfTheDungeons.Domain/Parties/PartyLobby.cs) собирает
подтверждения на одну редакцию состава. После старта передавайте место
отправителя и его решение в [PartyCampaign.Play](../../src/BossOfTheDungeons.Domain/Parties/PartyCampaign.cs).
[PartyBattle](../../src/BossOfTheDungeons.Domain/Battles/PartyBattle.cs) останавливает
общие часы на одном герое. В [журнале хоста](replays.md#сетевой-журнал-хоста)
каждая запись содержит один принятый запрос и все его решения. Проверить
повтор боя и разбор можно без запуска комнаты.

```sh
dotnet test --project tests/BossOfTheDungeons.Domain.Tests -c Release --filter-class BossOfTheDungeons.Tests.Battles.PartyBattleTests
dotnet test --project tests/BossOfTheDungeons.Tests -c Release --filter-class BossOfTheDungeons.Tests.Progression.PartyCampaignTests BossOfTheDungeons.Tests.Persistence.NetworkJournalTests BossOfTheDungeons.Tests.Persistence.PartyReplayTests
dotnet test --project tests/BossOfTheDungeons.Tests -c Release --filter-class BossOfTheDungeons.Tests.Interface.PartyReviewTests BossOfTheDungeons.Tests.Interface.PrayerScreenTests
```

В [Fixtures](../../tests/BossOfTheDungeons.Tests/Fixtures) лежат четыре массива
решений для проверки голосования о маршруте, подъёма союзника, очищения
и передышки. [ExampleSave](../../tests/BossOfTheDungeons.Tests/Interface/ExampleSave.cs)
задаёт сид и состав, применяет решения и готовит журнал в памяти.
Для разбора в игре укажите путь к базе SQLite в `--review`.

## Где искать правило

- [Domain](../../src/BossOfTheDungeons.Domain) содержит правила.
  [Campaign.Play](../../src/BossOfTheDungeons.Domain/Campaigns/Campaign.cs) проверяет решение
  в текущей фазе и записывает его после применения.
  [Combat.Preview](../../src/BossOfTheDungeons.Domain/Battles/Combat.cs) рассчитывает
  действие героя на копии боя. После подтверждения `Combat.Commit`
  продвигает [часы](../../src/BossOfTheDungeons.Domain/Battles/Resolution/TurnResolver.Time.cs)
  и разрешает ходы врагов до следующего ввода.
  [RunRandom](../../src/BossOfTheDungeons.Domain/Randomness/RunRandom.cs) разделяет потоки
  случайности боя, разведки, добычи, лавки, кузни и контрактов.
  [Atlas](../../src/BossOfTheDungeons.Domain/Expeditions/Atlas.cs) ведёт дерево, текущую
  вылазку, порядок правителей и рекорды. [AtlasRooms](../../src/BossOfTheDungeons.Domain/Expeditions/AtlasRooms.cs)
  готовит встречу с учётом номера входа, пути и опасностей.
  [EssencePlan](../../src/BossOfTheDungeons.Domain/Crafting/EssencePlan.cs) задаёт
  общие для примерки и оплаты условия ковки, шансы и границы свойств.
- [Приложение](../../src/BossOfTheDungeons) соединяет [терминальный интерфейс](../../src/BossOfTheDungeons.Presentation)
  и [хранилище походов и хроники](../../src/BossOfTheDungeons.Infrastructure/Persistence).
  [SaveStore](../../src/BossOfTheDungeons.Infrastructure/Persistence/SaveStore.cs)
  работает с [локальной базой SQLite](../../src/BossOfTheDungeons.Infrastructure/Persistence/SaveDbContext.cs)
  внутри проекта `Infrastructure`. Сервер Дозора хранит рейтинг в
  [собственной базе PostgreSQL](../../src/BossOfTheDungeons.ExpeditionHost/Infrastructure/Postgres).
  [Layout](../../src/BossOfTheDungeons.Presentation/Rendering/Layout.cs) размещает сцены и меню в сетке
  [Canvas](../../src/BossOfTheDungeons.Presentation/Rendering/Canvas.cs). Цвет добавляется после расчёта
  ширины строк. [Terminal](../../src/BossOfTheDungeons.Presentation/Rendering/Terminal.cs) выводит изменившиеся
  строки и перерисовывает весь кадр при изменении размера окна.
- [Тесты](../../tests) проверяют правила, восстановление похода,
  управление через сценарии ввода и [баланс](../balance/README.md).
  Для воспроизведения дефекта запускайте игру с `--no-save` либо с отдельным
  `--save` вне репозитория.

## Проверка оконного клиента

[Оконный клиент](../player/combat/desktop.md) собирается вместе с решением.
Воспроизведение похода, ввод и преобразование координат проверяются без GPU.

```sh
dotnet test --project tests/BossOfTheDungeons.Tests -c Release --filter-namespace BossOfTheDungeons.Tests.Desktop
```

Отдельно проверьте реальную загрузку текстур, шрифтов и инициализацию MonoGame.
На Linux с Mesa и программным OpenGL можно получить кадр без рабочего стола.
На Ubuntu для этого нужны пакеты `libegl1`, `libegl-mesa0`, `libgl1` и `libgl1-mesa-dri`.
Выберите свободное имя PNG. Для сравнения см. [снимок этого хода](../player/combat/images/desktop-gates.png).

```sh
SDL_VIDEODRIVER=offscreen EGL_PLATFORM=surfaceless LIBGL_ALWAYS_SOFTWARE=1 ALSOFT_DRIVERS=null \
  dotnet run --project src/BossOfTheDungeons.Desktop -c Release --no-build -- \
  --demo --still --capture gates.png
```

В [Assets](../../src/BossOfTheDungeons.Desktop/Assets) хранятся оригинальные
иллюстрации героев, врагов, регионов и приёмов, созданные с помощью генератора изображений,
и шрифты DejaVu с [условиями распространения](../../src/BossOfTheDungeons.Desktop/Assets/DejaVu-LICENSE.txt).
PNG и TTF встроены в сборку. При замене листа с фигурами проверьте границы
спрайтов в [Illustrations](../../src/BossOfTheDungeons.Desktop/Rendering/Illustrations.cs)
и привязку суставов в [Skeleton](../../src/BossOfTheDungeons.Desktop/Rendering/Skeleton.cs).

Для проверки позднего боя добавьте `--save /путь/к/походу.sqlite` вместо `--demo`.
Убедитесь, что на снимке видны новый регион, фазы хранителей и все ячейки
умений. [Проверка передачи комнаты](handoff.md#передача-между-клиентами)
запускает терминальный процесс с сетевым клиентом Desktop. Проверка
[поставки](publishing.md) отдельно запускает графику из распакованного архива.
