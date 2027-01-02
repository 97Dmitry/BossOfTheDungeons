# Проверка баланса

[Документация](../README.md) · [Спецификации](../design/README.md) · [Сборка и тестирование](../development/README.md)

В симуляциях бот принимает решения, а игровой движок рассчитывает исход. Результат зависит
от тактики, маршрута и состава отряда. Доля побед бота показывает,
как меняется сложность для выбранной стратегии. Для оценки опыта игроков
нужны отдельные игровые сессии.

## Запуск

Выполните из корня репозитория все симуляции или выберите один класс.
Флаг `--output Detailed` выводит результаты отдельных серий.

```sh
dotnet test --project tests/BossOfTheDungeons.Simulation.Tests -c Release
dotnet test --project tests/BossOfTheDungeons.Simulation.Tests -c Release --filter-class BossOfTheDungeons.Tests.Simulation.TacticalReleaseTests --output Detailed
```

| Вопрос | Класс симуляции |
| --- | --- |
| Как прошли Эхо [72 сборки](paths.md) и когда пригодился четвёртый талант? | [SpecializationTests](../../tests/BossOfTheDungeons.Simulation.Tests/Heroes/SpecializationTests.cs) |
| Сколько здоровья спасает [«Противоядие»](antidote.md) и что теряет Зверолов? | [AntidoteTests](../../tests/BossOfTheDungeons.Simulation.Tests/Heroes/AntidoteTests.cs) |
| Как Страж [встречает «Набат»](guardian.md) и что даст второе очко за хранителя? | [GuardianTests](../../tests/BossOfTheDungeons.Simulation.Tests/Heroes/GuardianTests.cs) |
| [Стоит ли отдать броню за яд](crossings.md) и как меняется выбор хода в 40 новых группах? | [CrossingTests](../../tests/BossOfTheDungeons.Simulation.Tests/Heroes/CrossingTests.cs) |
| [Успеет ли воин взять броню](talent-routes.md) до «Рассечения»? | [TalentRouteTests](../../tests/BossOfTheDungeons.Simulation.Tests/Heroes/TalentRouteTests.cs) |
| Сколько ходов и фляг стоит [совместная защита](joint-defense.md) для двух, трёх и четырёх героев? | [BraceComparisonTests](../../tests/BossOfTheDungeons.Simulation.Tests/Parties/BraceComparisonTests.cs) |
| Как [тайник у колодца](camp-cache.md) влияет на доход, кузню и победы над Ключником? | [CacheEconomyTests](../../tests/BossOfTheDungeons.Simulation.Tests/Economy/CacheEconomyTests.cs) |
| Чем отличается риск в [Затопленном склепе](flooded-crypt.md) и Сокровищнице? | [CryptBalanceTests](../../tests/BossOfTheDungeons.Simulation.Tests/Economy/CryptBalanceTests.cs) |
| Как талант влияет на [выбор хода](builds.md#примеры-решений) в одном и том же бою? | [TacticalChoiceTests](../../tests/BossOfTheDungeons.Simulation.Tests/Combat/TacticalChoiceTests.cs) |
| Все ли [48 сборок](builds.md) проходят три круга с кузней и без неё? | [TacticalReleaseTests и TacticalForgeReleaseTests](../../tests/BossOfTheDungeons.Simulation.Tests/Heroes/BuildDiversityTests.cs) |
| Как на исход влияют маршрут и ставка? | [AtlasRouteComparisonTests](../../tests/BossOfTheDungeons.Simulation.Tests/Expeditions/AtlasRouteComparisonTests.cs) |
| Как меняется результат при перестановке правителей? | [AtlasTrialComparisonTests](../../tests/BossOfTheDungeons.Simulation.Tests/Expeditions/AtlasTrialComparisonTests.cs) |
| Как влияют молитвы и воскрешение? | [PrayerComparisonTests](../../tests/BossOfTheDungeons.Simulation.Tests/Parties/PrayerComparisonTests.cs) и [RescueComparisonTests](../../tests/BossOfTheDungeons.Simulation.Tests/Parties/RescueComparisonTests.cs) |
| Справляются ли отряды разного размера с тремя кругами и испытанием? | [PartyReleaseTests](../../tests/BossOfTheDungeons.Simulation.Tests/Parties/PartyReleaseTests.cs) |

## Что сравнивать

Для проверки [48 сборок](../design/specs/release/build-diversity.md)
возьмите два плана на каждый из 24 подклассов. Серии с кузней и без неё
используют одинаковые 32 сида, по 1536 стартов в каждом варианте.
Для каждого плана проверьте число третьих корон от всех стартов.
Отдельно сравните доли прошедших Эхо, получивших первую корону и
дошедших от первой до третьей с обновлением снаряжения.
[Требования к подготовке](../design/specs/endgame/preparation.md)
задают пороги для сравнения с простыми действиями и слабыми сборками.

Для проверки [отрядов](../design/specs/coop/expedition.md) разделите
результаты по числу героев. На копиях победившего отряда сравните
все шесть порядков [испытания](../design/specs/endgame/atlas-trials.md).
Укажите, сколько отрядов дошло до испытания и сколько победило в каждом порядке.

Чтобы проверку можно было повторить, приложите к изменению ревизию кода,
команду, сиды, состав, правила выбора действий, число стартов и результат.
При сравнении двух вариантов покажите и выигранные, и потерянные бои.
Если меняли параметры по результатам прогона, проверьте их на независимой выборке.

## Контрольная стратегия без развития подкласса

[BalanceTests](../../tests/BossOfTheDungeons.Simulation.Tests/Balance/BalanceTests.cs)
запускает каждый стартовый класс на сидах от 0 до 127. Бот контрольной
группы выбирает снаряжение и приёмы, пропускает развитие подкласса, срывы
и усиления. Выборка из 128 стартов уменьшает вклад отдельного сида. Серия
проверяет, насколько далеко можно пройти без подготовки к Эху.

| Класс | Победа на этаже 16 | На этаже 20 | На этаже 24 |
| --- | ---: | ---: | ---: |
| Воин | 97 | 31 | 0 |
| Тень | 122 | 66 | 2 |
| Маг | 89 | 40 | 0 |

Из прошедших кампанию первый парный бой преодолели от 32% до 54%,
оба боя — менее 2%. Сигналом для разбора служат значения выше 60% на
20-м этаже или выше 10% на 24-м среди победителей кампании. Порог для
первой пары учитывает результат Тени. На последней паре допускается
меньший разброс, поскольку она проверяет подготовку на протяжении всего Эха.
Эти пределы относятся к поведению бота на фиксированных сидах.

## Находки и контракты

[Сравнение находок](../../tests/BossOfTheDungeons.Simulation.Tests/Heroes/FoundBuildTests.cs)
включает все старты с сида 43000, в том числе без нужной страницы. Для огня
берутся 256 стартов на сборку, для яда — 1024. Для особого эффекта «Перегона
яда» нужно получить страницу, выбрать приём и иметь на цели две дозы яда.
На 1024 стартах Алхимика бот выбрал приём без смены связей 9 раз в 2541
встрече с уравненными расходами. В двух случаях он потратил дозы яда.

[Контракты](../../tests/BossOfTheDungeons.Simulation.Tests/Expeditions/ContractComparisonTests.cs)
проверяются на сидах 300–363. Для Плута без ковки из 100 подписанных
контрактов «До звона» выполнено 18. Награду надели 14 раз.
[Прохождение без уникальных предметов](../../tests/BossOfTheDungeons.Simulation.Tests/Heroes/SignatureBalanceTests.cs)
использует сиды 6000–6063 для каждого подкласса. Среди 64 стартов
Оккультиста 23 завершили Эхо. В двух вариантах продолжения этого же похода
первую корону получили 10 и 5 героев. Расширенные серии позволяют проверить
редкие исходы при неизменных требованиях к наградам и победам.
