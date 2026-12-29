# Разработка

[Документация](../README.md) → Разработка · [Процесс SDD](workflow.md) · [Воспроизведение](replays.md)

[Граф проектов и схемы C4](architecture.md) · [Принятые решения](decisions.md) ·
[Запуск для двух игроков](../player/network.md) · [Поставка](publishing.md) ·
[Ежедневные экспедиции и сервер рейтинга](expeditions.md)

Команды запускайте из корня решения. Для сборки игры из исходников нужны
.NET SDK 11 из [global.json](../../global.json), Node.js 24 и npm 11 в `PATH`.
При первой сборке NuGet восстанавливает [зависимости решения](../../Directory.Packages.props).
[Цель MSBuild](../../src/BossOfTheDungeons.Infrastructure/Persistence/PGlite/Runtime/PGlite.targets)
вызывает `npm ci` в каталоге промежуточных файлов `obj` и устанавливает PGlite
по [зафиксированным версиям](../../src/BossOfTheDungeons.Infrastructure/Persistence/PGlite/Runtime/package-lock.json).
Для запуска из исходников игра использует системный Node.js.
[Однофайловая поставка](publishing.md) включает собственный исполняемый файл Node.js.

```sh
dotnet build BossOfTheDungeons.sln -c Release
dotnet test -c Release
dotnet format BossOfTheDungeons.sln --verify-no-changes
git diff --check
```

Для полного прогона нужен работающий Docker с Linux-контейнерами. Только
`Backend.Tests` поднимает временный PostgreSQL. Остальные наборы можно
запустить по отдельности без Docker.

## Независимые наборы тестов

| Проект | Что можно проверить отдельно |
| --- | --- |
| [Domain.Tests](../../tests/BossOfTheDungeons.Domain.Tests) | Правила и граничные случаи боя, походов и снаряжения без сервера и PGlite |
| [Tests](../../tests/BossOfTheDungeons.Tests) | Границы проектов, сеансы, хранение, терминал, документация и сетевые сценарии |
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

## Проверка сетевого режима

[Публикация одним файлом и проверка ретранслятора](publishing.md) ·
[Безопасная передача и восстановление](handoff.md)

```sh
dotnet test --project tests/BossOfTheDungeons.Tests -c Release --filter-namespace BossOfTheDungeons.Tests.Network
dotnet test --project tests/BossOfTheDungeons.Tests -c Release --filter-class BossOfTheDungeons.Tests.Persistence.NetworkJournalTests
```

Тесты открывают временные локальные порты на loopback. Проверка двух
процессов использует отдельную базу PGlite во временном каталоге.

## Правила отряда

[PartyLobby](../../src/BossOfTheDungeons.Domain/Parties/PartyLobby.cs) собирает
подтверждения на одну редакцию состава. После старта передавайте место
отправителя и его решение в [PartyCampaign.Play](../../src/BossOfTheDungeons.Domain/Parties/PartyCampaign.cs).
[PartyBattle](../../src/BossOfTheDungeons.Domain/Battles/PartyBattle.cs) останавливает
общие часы на одном герое. [Групповой журнал](replays.md) хранит состав
и принятые решения. Для проверки не нужны сеть или второй терминал.

```sh
dotnet test --project tests/BossOfTheDungeons.Domain.Tests -c Release --filter-class BossOfTheDungeons.Tests.Battles.PartyBattleTests
dotnet test --project tests/BossOfTheDungeons.Tests -c Release --filter-class BossOfTheDungeons.Tests.Progression.PartyCampaignTests BossOfTheDungeons.Tests.Persistence.PartyReplayTests
dotnet test --project tests/BossOfTheDungeons.Tests -c Release --filter-class BossOfTheDungeons.Tests.Interface.PartyReviewTests BossOfTheDungeons.Tests.Interface.PrayerScreenTests
```

Тесты интерфейса воспроизводят [четыре контрольные записи](../../tests/BossOfTheDungeons.Tests/Fixtures)
для проверки голосования о маршруте, подъёма союзника, очищения и передышки.
Команда игры `--review` открывает каталог действующей базы PGlite.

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
  работает с [локальной базой PGlite](../../src/BossOfTheDungeons.Infrastructure/Persistence/PGlite)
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
