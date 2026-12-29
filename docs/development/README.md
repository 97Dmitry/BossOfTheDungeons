# Разработка

[Документация](../README.md) → Разработка · [Процесс SDD](workflow.md) · [Совместимость](replays.md)

[Граф проектов и схемы C4](architecture.md) · [Принятые решения](decisions.md) ·
[Запуск для двух игроков](../player/network.md) · [Поставка](publishing.md)

Команды запускайте из корня решения. Для сборки игры из исходников нужны
.NET SDK 11 из [global.json](../../global.json), Node.js 24 и npm 11 в `PATH`.
При первой сборке NuGet восстанавливает клиент SignalR и тестовые зависимости.
[Цель MSBuild](../../src/BossOfTheDungeons.PGlite/Runtime/PGlite.targets)
вызывает `npm ci` в каталоге промежуточных файлов `obj` и устанавливает PGlite
по [зафиксированным версиям](../../src/BossOfTheDungeons.PGlite/Runtime/package-lock.json).
Для запуска из исходников игра использует системный Node.js.
[Однофайловая поставка](publishing.md) включает собственный исполняемый файл Node.js.

```sh
dotnet build BossOfTheDungeons.sln -c Release
dotnet test -c Release
dotnet format BossOfTheDungeons.sln --verify-no-changes
git diff --check
```

## Независимые наборы тестов

| Проект | Что можно проверить отдельно |
| --- | --- |
| [Domain.Tests](../../tests/BossOfTheDungeons.Domain.Tests) | Правила и граничные случаи боя, походов и снаряжения без сервера и PGlite |
| [Tests](../../tests/BossOfTheDungeons.Tests) | Границы проектов, сеансы, хранение, терминал, документация и сетевые сценарии |
| [Simulation.Tests](../../tests/BossOfTheDungeons.Simulation.Tests) | Длинные серии боёв и сравнение сборок без клиентского или серверного проекта |
| [TestSupport](../../tests/BossOfTheDungeons.TestSupport) | Общие персонажи, тестовые бои и боты. Библиотека для трёх наборов |

```sh
dotnet test --project tests/BossOfTheDungeons.Domain.Tests -c Release
dotnet test --project tests/BossOfTheDungeons.Tests -c Release
dotnet test --project tests/BossOfTheDungeons.Simulation.Tests -c Release
dotnet test --project tests/BossOfTheDungeons.Tests -c Release --filter-namespace BossOfTheDungeons.Tests.Architecture
```

Для фильтра по классу укажите проект с нужным тестом. Иначе Microsoft.Testing.Platform
может завершить остальные модули с кодом 8 при пустой выборке. [CI](../../.github/workflows/verify.yml)
разделяет прогоны, проверяет сборку на Windows и Linux, форматирование,
зависимости и запуск опубликованного ретранслятора на Linux.

## Проверка сетевого режима v16

[Публикация одним файлом и проверка ретранслятора](publishing.md) ·
[Безопасная передача и восстановление](handoff.md)

```sh
dotnet test --project tests/BossOfTheDungeons.Tests -c Release --filter-namespace BossOfTheDungeons.Tests.Network
dotnet test --project tests/BossOfTheDungeons.Tests -c Release --filter-class BossOfTheDungeons.Tests.Persistence.NetworkJournalTests
```

Тесты открывают временные локальные порты на loopback. Проверка двух
процессов использует отдельную базу PGlite во временном каталоге.

## Правила отряда v15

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

Тесты интерфейса воспроизводят четыре контрольные записи из исходников.
Это [выбор маршрута на двоих](examples/party.v15.json),
[подъём союзника](examples/revival.v15.json), [очищение](examples/cleansing.v15.json)
и [передышка](examples/respite.v15.json). Эти JSON-файлы используются только
в тестах. Команда `--review` открывает каталог действующей базы PGlite.
Переноса прежних сохранений нет.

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
  и [хранилище походов и хроники](../../src/BossOfTheDungeons.Storage).
  [SaveStore](../../src/BossOfTheDungeons.Storage/PGlite/SaveStore.cs) работает
  с данными игры через [отдельный проект PGlite](../../src/BossOfTheDungeons.PGlite).
  [Layout](../../src/BossOfTheDungeons.Presentation/Rendering/Layout.cs) размещает сцены и меню в сетке
  [Canvas](../../src/BossOfTheDungeons.Presentation/Rendering/Canvas.cs). Цвет добавляется после расчёта
  ширины строк. [Terminal](../../src/BossOfTheDungeons.Presentation/Rendering/Terminal.cs) выводит изменившиеся
  строки и перерисовывает весь кадр при изменении размера окна.
- [Тесты](../../tests) проверяют правила, восстановление похода,
  управление через сценарии ввода и [баланс](../balance/README.md).
  Для воспроизведения дефекта запускайте игру с `--no-save` либо с отдельным
  `--save` вне репозитория.
