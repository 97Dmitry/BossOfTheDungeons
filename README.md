# Boss of the Dungeons · Собор безымянных

Пошаговая RPG на C# и .NET 11. Играйте в одиночку или соберите
отряд до четырёх героев. Подберите умения и снаряжение, пройдите кампанию
и откройте Атлас Изнанки.

Под городом звонит колокол.
С каждым ударом с ворот исчезает одно имя. Пройдите 16 этажей, одолейте четырёх
хранителей и заберите корону Звонаря. В кампании и Эхе от гибели может спасти заранее купленная молитва.

[Пройдите два этажа за мага](docs/player/journey/playtest.md) и сравните свои действия в разборе боя.

[Карта проектов](docs/development/architecture.md) · [Тесты](docs/development/README.md) · [Поставка](docs/development/publishing.md)

## v19 · лагерь и тайник у колодца

![Лагерь у Ржавых врат на третьем этаже](docs/player/combat/images/camp.png)

В [MonoGame](docs/player/combat/desktop.md#лагерь-и-карта) подойдите к кузнецу
или откройте карту клавишей `M`. На ней можно сравнить награды трёх залов
и сразу перейти в кузню. В [терминале](docs/player/controls.md#план-лагеря-и-тайник)
эта же клавиша открывает план с номерами переходов. На сиде `37` после второй
победы загляните в колодец. В отряде решение об осмотре принимают все живые герои.

Для кандидата v19 нужен новый поход. [Редакции журналов](docs/development/replays.md)
изменились в обоих клиентах. Если хотите оставить старый поход, задайте другой файл
через `--save`.

## v18 · как изменится герой

В [оконной игре](docs/player/combat/desktop.md#примерка-и-развитие-героя) перетащите
вещь на героя или в ячейку. Кузня показывает урон обоих наборов при каждом исходе,
даже когда не хватает материалов. В [терминале](docs/player/controls.md) нажмите
`C`, чтобы сравнить вещь с надетой. В энциклопедии можно перейти от знакомого
противника к найденным у него вещам и приёмам.

## Два клиента, один поход

Начните в MonoGame, продолжите в терминале или соберите [смешанный отряд](docs/player/network.md).
Оба клиента открывают кампанию, Эхо, Атлас, испытания и Дозор. У них общий
формат сохранения и одни правила. В окне можно [повторить ход по событиям](docs/player/combat/desktop.md). Для знакомства
с боем запустите второй этаж за мага без сохранения.

```sh
dotnet run --project src/BossOfTheDungeons.Desktop -c Release -- --demo
```

![Учебный бой в MonoGame на сиде 37. Искра выбирает «Огненный шар».](docs/player/combat/images/desktop-gates.png)

[Тот же бой в терминале](docs/player/combat/images/terminal-gates.png) ·
[План версий v17–v23](docs/design/roadmap.md) · [Устройство боевой сцены](docs/design/specs/interface/desktop.md)

## Дозор · ежедневная экспедиция

За сутки все игроки получают один класс и сид. Победите первого хранителя
и соберите печати за прохождение предложенных путей. Лучшие попытки всех
игроков наносят общему боссу урон. Каждую попытку сервер воспроизводит
по решениям игрока. Рейтинг и остаток здоровья доступны без регистрации.

[Развернуть сервер и сыграть](docs/development/expeditions.md) ·
[Правила](src/BossOfTheDungeons.Domain/Watch/DailyWatch.cs) ·
[HTTP API](src/BossOfTheDungeons.ExpeditionHost/Api/WatchApi.cs) ·
[Транзакции рейтинга](src/BossOfTheDungeons.ExpeditionHost/Infrastructure/Postgres/WatchDatabase.Worker.cs)

## Как проверить архитектуру

| Сценарий | Механизм | Как проверить |
| --- | --- | --- |
| Сервер перезапустился после приёма заявки | PostgreSQL хранит очередь и квитанции. Проверяющие процессы разбирают задания через `SKIP LOCKED` | [Kestrel и PostgreSQL в Testcontainers](tests/BossOfTheDungeons.Backend.Tests/WatchTests.cs) |
| Прогноз хода совпадает с результатом атаки | [Правила боя](src/BossOfTheDungeons.Domain) применяются к копии состояния и к реальному бою | [Смена вариантов перед подтверждением](tests/BossOfTheDungeons.Domain.Tests/Battles/Timing/TurnTests.cs) |
| Ошибка записи при замене похода сохраняет прежний состав и историю | [Транзакция SQLite](src/BossOfTheDungeons.Infrastructure/Persistence/JournalRepository.cs) и [границы хранения](docs/development/decisions.md#adr-005--sqlite-и-журнал-решений) | [Тест с принудительной ошибкой вставки](tests/BossOfTheDungeons.Tests/Persistence/SaveStoreTests.cs) |
| Хост аварийно завершился во время передачи прав | [Протокол передачи](docs/development/handoff.md) фиксирует смену владельца независимо от сетевого ответа | [Запуск двух процессов и восстановление](tests/BossOfTheDungeons.Tests/Network/Processes/PartyProcessTests.Handoff.cs) |

[Архитектурные тесты](tests/BossOfTheDungeons.Tests/Architecture/DependencyTests.cs)
проверяют зависимости в файлах проектов и собранных DLL. Правила игры можно
запускать без терминала, ASP.NET Core и базы данных.

## Запуск на Windows и Linux

Откройте [GitHub Releases](https://github.com/97Dmitry/BossOfTheDungeons/releases)
и распакуйте архив для своей системы из раздела **Assets**.

| Система | Архив | Как запустить |
| --- | --- | --- |
| Windows x64 · окно | `BossOfTheDungeons.Desktop-win-x64.zip` | В папке игры откройте `BossOfTheDungeons.Desktop.exe` |
| Linux x64 с glibc · окно | `BossOfTheDungeons.Desktop-linux-x64.tar.gz` | В папке игры выполните `./BossOfTheDungeons.Desktop` |
| Windows x64 · терминал | `BossOfTheDungeons-win-x64.zip` | Откройте `BossOfTheDungeons.exe` |
| Linux x64 с glibc · терминал | `BossOfTheDungeons-linux-x64.tar.gz` | Выполните `./BossOfTheDungeons` |

В [обе поставки](docs/development/publishing.md) входят .NET и SQLite.
Для MonoGame нужен драйвер OpenGL. Сохраните все файлы распакованной папки.
Терминал запускается одним файлом.
Архивы `botd-relay` и `botd-expeditions` предназначены для операторов серверов.

### Игра в терминале

Чтобы запустить игру из исходников, установите **.NET SDK 11**.
Выполните команду в корне репозитория.

```sh
dotnet run --project src/BossOfTheDungeons -c Release
```

Для первого похода подойдёт окно **120×36** с моноширинным шрифтом и кириллицей.
Минимум — **42×16**. `↑↓` выбирают приём, `←→` меняют цель, `Enter` подтверждает.
Нажмите `?` для справки.

Очерёдность в бою определяет инициатива. Быстрые враги могут ударить
до вашего первого хода. Прогноз показывает ваше действие. Ответы врагов
попадут в журнал после подтверждения. У Горна и Звонаря появилась третья фаза.
[Как сыграть первый бой](docs/player/combat/tactics.md).

Чтобы потренироваться без сохранения, запустите

```sh
dotnet run --project src/BossOfTheDungeons -c Release -- --seed 37 --no-save
```

**Сохранения.** Игра хранит поход и хронику в одном файле SQLite.
По умолчанию это [`run.sqlite` в данных игрока](docs/player/saves.md).
Для отдельного похода выберите свободное имя через `--save ./second.sqlite`.
После выхода из игры `--review ./second.sqlite` откроет разбор,
а `--check-save ./second.sqlite` проверит базу, поход и хронику.
Импорта старых сохранений нет.

## Игра по сети

Скачайте один файл под Windows x64 или Linux x64 либо
[соберите его](docs/development/publishing.md). В главном меню выберите
**Создать игру** или **Подключиться**. Доступны локальная сеть,
[интернет и передача хоста](docs/player/network.md). Для интернета нужен
[ретранслятор](deploy/README.md) на доступном сервере. Хост получает
у оператора адрес и файл `host.key`, гости подключаются по приглашению.
Открывать порты у игроков дома не требуется.

Для совместной игры через интернет достаточно ретранслятора. Он пересылает
зашифрованный трафик между игроками, а файл SQLite остаётся у хоста отряда.
Оператор может запустить `RelayHost` как службу systemd без Docker и базы данных.
[Docker Compose](deploy/expeditions/compose.yaml) разворачивает отдельный
[сервер Дозора](docs/development/expeditions.md) (`ExpeditionHost`) и PostgreSQL
для проверки ежедневных попыток и ведения рейтинга.

Для проверки на одном компьютере создайте поход для двоих. Выберите имя и класс героя.

```sh
dotnet run --project src/BossOfTheDungeons -c Release -- --host 127.0.0.1:0 --save ./party.local.sqlite
```

Во втором терминале подключитесь через `--adr` по адресу, который показал
хост. [Запуск двух терминалов, сверка кода и продолжение похода](docs/player/network.md).
Проверено на одном компьютере. Для одиночной игры порт не открывается.

## Молитвы и помощь союзникам

В обычном походе с пятого этажа в лавке доступны [четыре молитвы](docs/player/prayers.md).
Выберите одну перед входом в бой. «О возврате» вернёт к выбору встречи при
полной гибели. На развилке Атласа можно сохранить уже собранную добычу.

В [отряде](docs/player/party.md) можно потратить Искру жизни на подъём
союзника прямо в бою. Откройте [разбор своего похода](docs/player/saves.md),
чтобы проверить решение. **R** находит предложение о спасении, **Enter**
открывает подробности.

## Поход

[Режимы](docs/player/modes.md) позволяют проверить сборку без фляги,
пройти Эхо без реакций или взять первую корону Атласа за одну жизнь.
В **Хронике** можно повторить условия попытки и сравнить время.
В лагере и разборе нажмите **R** для просмотра энциклопедии.

**Один этаж — один бой.** В лагере выберите один из трёх залов. После победы
примерьте добычу, усильте умения и решите, чем рискнуть на следующем этаже.
На каждом четвёртом этаже вас ждёт хранитель.

У [восьми классов](docs/player/builds/classes.md) разные стартовые приёмы и
усиления. Каждому доступны все 192 общих таланта, 21 обычное умение и
14 редких страниц. Воин может купить «Огненный шар» и решить, как использовать
поджог: бить горящих сильнее, обменивать огонь на барьер или сразу
превращать его в яд. После первого хранителя
выберите один из трёх подклассов героя. У каждого из 24 подклассов свои
ветви развития и [особая вещь](docs/player/journey/hunts.md).

С девятого этажа ищите в разведке источники [эссенций](docs/player/builds/forge.md).
В кузне можно добавить клинку нужный тип урона или усилить его на кольце.
Закалка свойства T1 даёт шанс превзойти обычный предел. При неудаче свойство
ослабнет, а менять эту вещь больше не получится при любом исходе.

После коронации открывается [Эхо](docs/player/journey/echo.md), а после победы
на 24-м этаже — [Атлас Изнанки](docs/player/atlas/README.md). В городе можно
уйти с добычей после первой встречи или поставить всё найденное на кон ради
печати района. Три печати открывают бой за Сердце города. Чтобы собрать
все три короны, готовьте героя к усилению врагов на каждом круге.

На карте откройте дерево Атласа клавишей `5`. В районе можно идти
к правителю короткой дорогой или пройти оба отряда ради добычи. Осада
и Поднятая тревога увеличивают риск и награду. После третьей короны
клавиша `6` открывает [испытание четырёх правителей](docs/player/atlas/README.md).
Выберите порядок первых трёх боёв. В финале Именник повторит опасные
эффекты правителей в обратном порядке.

[Первый поход](docs/player/journey/README.md) · [Бой](docs/player/combat/README.md) ·
[Сборки](docs/player/builds/README.md) · [Управление](docs/player/controls.md) ·
[Сохранения](docs/player/saves.md)

## Устройство решения

В [решении](BossOfTheDungeons.sln) четыре программы. Оба клиента могут
запустить комнату на компьютере хоста. Ретранслятор соединяет игроков, сервер Дозора
проверяет результаты и ведёт рейтинг. [Граф зависимостей](docs/development/architecture.md)
показывает, какие библиотеки входят в каждую поставку. Игра, сервер Дозора
и [симуляции баланса](tests/BossOfTheDungeons.Simulation.Tests) используют одни правила.

| Задача | С чего начать |
| --- | --- |
| Изменить правила боя или отряда | [Domain](src/BossOfTheDungeons.Domain) |
| Разобрать повтор запроса, запись хода или передачу хоста | [Комната](src/BossOfTheDungeons.Application/Rooms) и [сетевой журнал](src/BossOfTheDungeons.Application/Journals) |
| Проверить хранение похода и хроники | [SaveStore](src/BossOfTheDungeons.Infrastructure/Persistence/SaveStore.cs) и [модель EF Core](src/BossOfTheDungeons.Infrastructure/Persistence/SaveDbContext.cs) |
| Изменить оконный интерфейс или клавиши | [Desktop](src/BossOfTheDungeons.Desktop) |
| Изменить терминал и примерку | [Presentation](src/BossOfTheDungeons.Presentation) |
| Проверить подключение | [Хост и клиент](src/BossOfTheDungeons.Infrastructure/Multiplayer) и [протокол ретранслятора](src/BossOfTheDungeons.Relay/Transport) |
| Изменить проверку результатов | [WatchService](src/BossOfTheDungeons.Application/Watch/WatchService.cs) и [формат решений](src/BossOfTheDungeons.Contracts/Replays/DecisionCodec.cs) |
| Поднять сервер Дозора | [ExpeditionHost](src/BossOfTheDungeons.ExpeditionHost), [схема рейтинга](src/BossOfTheDungeons.ExpeditionHost/Infrastructure/Postgres/schema.sql) и [Docker Compose](deploy/expeditions/compose.yaml) |
| Запустить службу оператора отдельно от игры | [RelayHost](src/BossOfTheDungeons.RelayHost) и [Relay](src/BossOfTheDungeons.Relay) |

[Архитектурные решения](docs/development/decisions.md) ·
[Тесты зависимостей](tests/BossOfTheDungeons.Tests/Architecture/DependencyTests.cs) ·
[Сборка и проверки](docs/development/README.md)

## Архитектура C4

**Одиночный поход.** Главное свойство движка — бой можно
воспроизвести по сиду и решениям игрока. Этим пользуются прогноз, разбор
поражения и [сравнение 48 сборок с кузней и без неё](docs/balance/README.md).
Локальный хост запускается через `--host`. Гость подключается через `--adr`.

### C1 · Контекст системы

```mermaid
flowchart LR
    solo["Игрок"] -->|Выбирает клиент| game["Boss of the Dungeons<br/>Пошаговая RPG"]
    group["Хост и 1–3 друга<br/>локальный хост"] -->|Играют отрядом| game
    game -.->|HTTPS · решения и рейтинг| host["Дозор · ASP.NET Core"]
    host -->|Проверка и зачёт| pg[("PostgreSQL")]
    game -.->|Исходящие WebSocket| relay["Собственный ретранслятор<br/>Сервер оператора"]
```

Пунктир показывает необязательную связь с оператором.
Для одиночной игры внешние службы не нужны. В локальной сети предусмотрено
прямое подключение. В интернете игровой трафик зашифрован между гостем и хостом.
Оператор видит адреса и объём передачи.

### C2 · Одиночная игра с автосохранением

```mermaid
flowchart LR
    player["Игрок"] -->|Клавиатура| app
    player -->|Мышь или клавиатура| desktop
    subgraph current ["Boss of the Dungeons"]
        desktop["MonoGame · .NET 11<br/>Ввод, сцена и разбор"]
        desktop <-->|EF Core| save
        app["Терминальная игра<br/>Процесс .NET 11<br/>Ввод, правила и разбор"]
        save[("Файл SQLite<br/>Журнал решений и хроника")]
        app <-->|EF Core| save
    end
```

[Хранилище](src/BossOfTheDungeons.Infrastructure/Persistence) работает через
EF Core и SQLite в процессе игры. База не открывает сетевой порт.
В режиме `--no-save` игра обходится без базы.

[Приложение](src/BossOfTheDungeons) и [ядро](src/BossOfTheDungeons.Domain) работают
в одном процессе. `Campaign.Play` принимает решение по правилам текущей
фазы. `Combat.Preview` рассчитывает действие героя на копии боя. После
подтверждения `Combat.Commit` доводит бой до следующего решения или исхода.
При загрузке `Replay` заново применяет принятые решения.
Доступ к базе и терминал остаются за пределами ядра. [Проверки журнала](tests/BossOfTheDungeons.Tests/Persistence/Campaigns/ReleaseReplayTests.cs)
и [клавиатурные сценарии](tests/BossOfTheDungeons.Tests/Interface/Battles/TacticalScreenTests.cs)
позволяют проверить этот путь от запуска до повторного открытия.

### C2 · Локальный хост

```mermaid
flowchart LR
    owner["Игрок-хост"] --> host
    friends["1–3 друга"] --> guest
    subgraph hostmode ["Boss of the Dungeons · локальная сеть"]
        guest["Клиент · .NET<br/>Терминал или MonoGame<br/>Ввод и показ игры"]
        host["Хост · ASP.NET Core<br/>Любой клиент и Listen Server<br/>Проверка и расчёт хода"]
        log[("Файл SQLite хоста<br/>Журнал отряда и хроника")]
        guest -->|SignalR| host
        host <-->|EF Core| log
    end
```

Показан прямой путь по локальной сети. У каждого друга свой клиент.
Клиент отправляет команды, хост рассылает обновления по тому же соединению.
У каждого игрока один герой.
Хост играет на том же компьютере, где работает комната.
Оператор может установить
[самостоятельный ретранслятор](deploy/README.md) или запустить терминал с `--relay`.
Адрес даёт возможность связаться с игрой. Занятие места подтверждает хост.

Если хост записал покупку и связь оборвалась до ответа,
повтор запроса должен вернуть уже купленное умение без второго списания.
[Компоненты C3, размещение и разбор отказов](docs/development/architecture.md)
показывают, где проходит эта граница.

В бою действуют [инициатива и время](docs/design/specs/combat/initiative.md)
и [решения ИИ](docs/design/specs/combat/enemy-ai.md).
[Отряды из 2–4 героев](docs/design/specs/coop/party-combat.md) проходят игру
по журналу решений. [Проверка трёх кругов и финала](docs/balance/README.md).
В игре есть [Listen Server](docs/design/specs/network/listen-server.md),
[однофайловая поставка](docs/design/specs/network/connection.md) и
[передача хоста](docs/design/specs/network/handoff.md).

## Проект

[Документация](docs/README.md) · [План и спецификации](docs/design/README.md) ·
[Сборка и тесты](docs/development/README.md) · [Баланс](docs/balance/README.md)
