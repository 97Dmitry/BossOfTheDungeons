# Спецификации механик

[Документация](../README.md) · [Игровой цикл и экономика](game-loop.md) · [Работа по спецификации](../development/workflow.md)

[План v26–v31 · Развитие героя и отряда](roadmap.md) · [Бой в MonoGame и терминале](specs/interface/desktop.md)

[Как назвать место, написать реплику и объяснить выбор](../development/writing.md)

## Правила игры

| Область | Спецификации |
| --- | --- |
| Последний бой | [Запись одной встречи и просмотр без сохранения](specs/modes/battle-recordings.md) |
| Проба хода | [Переиграть бой с выбранного действия и сравнить исходы](specs/modes/battle-practice.md) |
| Дозор | [Ежедневный маршрут, очки и общий хранитель](specs/modes/daily-watch.md) |
| Мастерская | [Пользовательские залы, переходы и изолированные попытки](specs/modes/workshop.md) |
| Лагерь | [Карта, службы и тайник у колодца](specs/interface/camp.md) |
| Сюжет | [Имена на воротах, ответы и развязки](specs/modes/gate-names.md) |
| Обратная связь | [Кадры и свет](specs/interface/desktop.md#кадры-и-свет) · [Звук, субтитры, знаки состояний и нагрузка](specs/interface/feedback.md) |
| Поход | [Режимы и испытания](specs/modes/challenges.md) · [Хроника и энциклопедия](specs/interface/chronicle.md) · [Предпросмотр и отмена решения](specs/interface/visible-choices.md) |
| Порядок боя | [Инициатива и время](specs/combat/initiative.md) · [Выбор действия противником](specs/combat/enemy-ai.md) · [Взаимодействия врагов и фазы хранителей](specs/combat/coordinated-enemies.md) |
| Расчёт боя | [Мана и ауры](specs/combat/mana-and-auras.md) · [Урон и состояния](specs/combat/mixed-damage.md) · [Влияние сборки и способы противодействия](specs/combat/build-counters.md) |
| Развитие героя | [Общее дерево и подклассы](specs/progression/free-builds.md) · [Огонь и яд](specs/combat/keystones.md) · [Таланты подкласса и руны](specs/progression/schools-and-runes.md) |
| Приёмы и добыча | [Лавка и страницы](specs/progression/skill-drops.md) · [Грани приёмов](specs/progression/skill-facets.md) · [Редкая добыча](specs/progression/monster-loot.md) · [Именные охотники](specs/progression/unique-hunts.md) |
| Снаряжение | [Находки, меняющие сборку](specs/progression/build-defining-drops.md) · [Эссенции, перековка и закалка](specs/progression/advanced-crafting.md) |
| После Эха | [Атлас Изнанки](specs/endgame/atlas.md) · [Дерево, карты и маршруты](specs/endgame/atlas-routes.md) · [Испытание правителей](specs/endgame/atlas-trials.md) |
| Отряд | [Общий бой](specs/coop/party-combat.md) · [Поход и добыча](specs/coop/expedition.md) · [Гибель и воскрешение](specs/coop/revival.md) · [Молитвы](specs/progression/prayers.md) |
| Согласование действий | [Цели, готовность и «Щит к щиту»](specs/coop/joint-defense.md) |
| Сетевая игра | [Хост и гости](specs/network/listen-server.md) · [Подключение из одного файла](specs/network/connection.md) · [Передача хоста](specs/network/handoff.md) |
| Баланс | [Две сборки каждого подкласса](specs/release/build-diversity.md) · [Требования к подготовке в Эхе и Атласе](specs/endgame/preparation.md) |

## Как проверить изменение

- Покажите, что видит игрок до выбора и что меняется после него.
  Опишите исключения. Для новой угрозы приведите хотя бы один способ
  защититься без редкой вещи.
- Сверьте прогноз и результат одного решения. Проверьте отмену без списаний,
  повторное открытие и [воспроизведение журнала](../development/replays.md).
- Проверьте управление с клавиатуры и монохромный режим на экранах
  `42×16`, `75×24`, `76×16` и `120×36`.
- Зафиксируйте критерии до [контрольного прогона](../balance/README.md).
  При изменении порога объясните причину. Свяжите правила с тестами и
  обновите соответствующий раздел [руководства игрока](../README.md).
