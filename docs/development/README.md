# Разработка

[Документация](../README.md) → Разработка · [Процесс SDD](workflow.md) · [Совместимость](replays.md)

[Архитектура C4](architecture.md) связывает работающий путь команды в v15
с исходным кодом и проверками. Там же отдельно разобран проект Listen Server
на ASP.NET Core. Ниже приведены команды для текущей одиночной версии.

Команды запускайте из корня решения. На Linux x64 проверено с SDK 11.0.101
и C# 15. У игры нет внешних библиотек. Для тестов при первом запуске потребуется
восстановить пакеты из NuGet.

```sh
dotnet build BossOfTheDungeons.sln -c Release
dotnet test -c Release
dotnet format BossOfTheDungeons.sln --verify-no-changes
git diff --check
```

## Правила отряда v15

[PartyLobby](../../BossOfTheDungeons.Core/Dungeons/PartyLobby.cs) собирает
подтверждения на одну редакцию состава. После старта передавайте место
отправителя и его решение в [PartyCampaign.Play](../../BossOfTheDungeons.Core/Dungeons/PartyCampaign.cs).
[PartyBattle](../../BossOfTheDungeons.Core/Dungeons/PartyBattle.cs) останавливает
общие часы на одном герое. [Групповой журнал](replays.md) хранит состав
и принятые решения. Для проверки не нужны сеть или второй терминал.

```sh
dotnet test -c Release --filter-class BossOfTheDungeons.Tests.Battles.PartyBattleTests BossOfTheDungeons.Tests.Progression.PartyCampaignTests BossOfTheDungeons.Tests.Persistence.PartyReplayTests
dotnet run --project BossOfTheDungeons -c Release -- --review docs/development/examples/party.v15.json --plain
```

## Где искать правило

- [Core](../../BossOfTheDungeons.Core) содержит правила.
  [Campaign.Play](../../BossOfTheDungeons.Core/Dungeons/Campaign.cs) проверяет решение
  в текущей фазе и записывает его после применения.
  [Combat.Preview](../../BossOfTheDungeons.Core/Dungeons/Combat.cs) рассчитывает
  действие героя на копии боя. После подтверждения `Combat.Commit`
  продвигает [часы](../../BossOfTheDungeons.Core/Dungeons/TurnResolver.Time.cs)
  и разрешает ходы врагов до следующего ввода.
  [RunRandom](../../BossOfTheDungeons.Core/Dungeons/RunRandom.cs) разделяет потоки
  случайности боя, разведки, добычи, лавки, кузни и контрактов.
  [Atlas](../../BossOfTheDungeons.Core/Dungeons/Atlas.cs) ведёт дерево, текущую
  вылазку, порядок правителей и рекорды. [AtlasRooms](../../BossOfTheDungeons.Core/Dungeons/AtlasRooms.cs)
  готовит встречу с учётом номера входа, пути и опасностей.
  [EssencePlan](../../BossOfTheDungeons.Core/Dungeons/EssencePlan.cs) задаёт
  общие для примерки и оплаты условия ковки, шансы и границы свойств.
- [Приложение](../../BossOfTheDungeons) отвечает за ввод, вывод и сохранение.
  [Layout](../../BossOfTheDungeons/GUI/Layout.cs) размещает сцены и меню в сетке
  [Canvas](../../BossOfTheDungeons/GUI/Canvas.cs). Цвет добавляется после расчёта
  ширины строк. [Terminal](../../BossOfTheDungeons/GUI/Terminal.cs) выводит изменившиеся
  строки и перерисовывает весь кадр при изменении размера окна.
- [Тесты](../../BossOfTheDungeons.Tests) проверяют правила, восстановление похода,
  управление через сценарии ввода и [баланс](../balance/README.md).
  Для воспроизведения дефекта запускайте игру с `--no-save` либо с отдельным
  `--save` вне репозитория.
