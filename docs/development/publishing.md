# Поставка двух клиентов, Дозора и ретранслятора

[Разработка](README.md) · [Инструкция игроку](../player/network.md) · [Инструкция оператору](../../deploy/README.md) · [Спецификация](../design/specs/network/connection.md)

## GitHub Releases

Номер версии задаёт `<Version>` в [Directory.Build.props](../../Directory.Build.props).
Для нового выпуска сначала внесите изменение версии в `master` через PR.
Тег состоит из буквы `v` и полной версии сборки. Для предварительных
сборок допустимы суффиксы `-alpha.1`, `-beta.1` и `-rc.1` с номером итерации.
GitHub помечает такие выпуски как **Pre-release** и сохраняет текущий **Latest**.

### Выпуск через интерфейс

Откройте [Actions → Release](https://github.com/97Dmitry/BossOfTheDungeons/actions/workflows/release.yml),
нажмите **Run workflow**, выберите ветку `master` и режим.

| Режим | Что произойдёт |
| --- | --- |
| `check` (по умолчанию) | Проверки и сборка. Скачайте `release-assets` со страницы запуска в течение семи дней. Тег и релиз не создаются. |
| `draft` | После проверок GitHub подготовит черновик с файлами и списком изменений. Проверьте его в [Releases](https://github.com/97Dmitry/BossOfTheDungeons/releases) и нажмите **Publish release**. |
| `publish` | После проверок GitHub опубликует выпуск для проверенного коммита и создаст тег, если его ещё нет. |

### Выпуск через тег

Отправка тега на коммит из `master` **запускает публикацию**. Проверьте
номер версии в удалённой ветке. Команды для Bash читают номер из того же
коммита, на который ставят тег.

```sh
git fetch origin master &&
version=$(git show origin/master:Directory.Build.props | sed -n 's|.*<Version>\([^<]*\)</Version>.*|\1|p') &&
test -n "$version" && git tag -a "v$version" origin/master -m "Boss of the Dungeons v$version" &&
  git push origin "refs/tags/v$version"
```

[Release](../../.github/workflows/release.yml) проверяет версию и коммит,
затем вызывает [Verify](../../.github/workflows/verify.yml). Для выпуска
нужны успешные тесты на Windows и Linux, симуляции, проверки SQLite,
ретранслятора и сервера Дозора в Docker. Право записи в репозиторий
получает только задание публикации. Оно забирает проверенные файлы
из того же запуска, сверяет контрольные суммы и добавляет инструкции
для игроков и автоматически составленный GitHub список изменений.

Если тег указывает на другой коммит или для версии уже существует выпуск
либо черновик, публикация остановится. Откройте имеющийся черновик и проверьте
все шесть архивов и `SHA256SUMS` перед публикацией. Если загрузка оборвалась,
неполный черновик можно удалить и повторить запуск для того же коммита.
Для исправления уже опубликованной версии выпустите следующую.

### Файлы релиза

- `BossOfTheDungeons.Desktop-win-x64.zip` и `BossOfTheDungeons.Desktop-linux-x64.tar.gz` содержат папку игры с MonoGame, нативными библиотеками и лицензиями. Распакуйте её целиком.
- `BossOfTheDungeons-win-x64.zip` и `BossOfTheDungeons-linux-x64.tar.gz` содержат по одному исполняемому файлу игры.
- `botd-relay-linux-x64.tar.gz` содержит [ретранслятор и файлы службы](../../deploy/README.md).
- `botd-expeditions.tar.gz` предназначен для [развёртывания Дозора с PostgreSQL](expeditions.md).
- `SHA256SUMS` содержит суммы шести архивов. Чтобы проверить скачанные файлы в Linux, выполните `sha256sum --check --ignore-missing SHA256SUMS` в папке загрузки. В PowerShell сравните `Get-FileHash .\BossOfTheDungeons-win-x64.zip -Algorithm SHA256` со строкой этого архива.

Для локальной проверки после сборки и проверки игры и ретранслятора
из следующего раздела выполните из корня репозитория команды ниже.
Понадобятся Docker Compose, инструменты из [инструкции Дозора](expeditions.md),
`zip` и `unzip`. [Упаковка](../../scripts/package-release.sh) требует новый
или пустой выходной каталог и не обращается к GitHub.

```sh
scripts/publish-expeditions.sh artifacts/release
scripts/verify-expeditions.sh artifacts/release
scripts/package-release.sh artifacts/release artifacts/github-release
(cd artifacts/github-release && sha256sum --check SHA256SUMS)
```

## Сборка

Запустите [скрипт публикации](../../scripts/publish.sh) из корня решения
на Linux x64. Потребуются SDK .NET 11 из [global.json](../../global.json),
Bash, GNU coreutils, tar, gzip, zip, unzip, file, Mesa с OpenGL и доступ к NuGet.

```sh
scripts/publish.sh artifacts/release
scripts/verify-release.sh artifacts/release
cd artifacts/release
sha256sum --check SHA256SUMS
sha256sum --check desktop.sha256
tar -tzf botd-relay-linux-x64.tar.gz
./linux-x64/BossOfTheDungeons --licenses
./relay-linux-x64/BossOfTheDungeons.RelayHost --licenses
```

Первый аргумент каждого скрипта задаёт каталог результата. [Проверка поставки](../../scripts/verify-release.sh)
сверяет суммы, лицензии и состав сборок для обеих платформ. В ретранслятор
входят только `RelayHost`, `Relay` и среда выполнения. Скрипт запускает игру
на Linux без `dotnet` в `PATH`, создаёт сохранение и копирует файл SQLite.
На копии проверяет `--check-save` и продолжение похода в другом процессе.
Скрипт проходит два зала за мага и сравнивает запись второго боя
с [учебной записью](../../examples/fireball.botd) байт в байт.
Затем запускает извлечённую службу на локальном динамическом порту
и проверяет связь через `--check-relay` из опубликованной игры.
[Проверка Desktop](../../scripts/verify-desktop.sh) распаковывает оба
архива, сверяет библиотеки и лицензии. Версия Linux запускается с программным
OpenGL и выводит PNG учебного боя и его разбора. Формат PE и вид подсистемы Windows
проверяются на Linux. Отдельное задание CI на Windows запускает Desktop
с `--help` и открывает запись боя в консольной игре.
Для новой поставки выберите пустой каталог.
Публикуйте контрольные суммы по доверенному каналу.

| Файл | Назначение |
| --- | --- |
| `win-x64/BossOfTheDungeons.exe` | Игра и режим `--relay` под Windows x64 |
| `linux-x64/BossOfTheDungeons` | Игра и режим `--relay` под Linux x64 с glibc |
| `relay-linux-x64/BossOfTheDungeons.RelayHost` | Отдельный сервер оператора для Linux x64 без игровых сборок |
| `botd-relay-linux-x64.tar.gz` | Сервер оператора, инструкция, [служба systemd](../../deploy/botd-relay.service) и [пример конфигурации](../../deploy/botd-relay.conf.example) |
| `BossOfTheDungeons.Desktop-*` | [Сборки оконного клиента](../../scripts/publish-desktop.sh) для обеих платформ |
| `desktop.sha256` | Суммы двух архивов Desktop до общей упаковки |
| `SHA256SUMS` | До упаковки содержит суммы трёх исполняемых файлов и архива ретранслятора |

В Windows выполните `Get-FileHash .\BossOfTheDungeons.exe -Algorithm SHA256`.
В Linux при потере признака исполняемого файла выполните `chmod u+x ./BossOfTheDungeons`.
[Однофайловая поставка .NET](https://learn.microsoft.com/dotnet/core/deploying/single-file/overview)
включает .NET и ASP.NET Core. При старте среда может распаковать собственные
библиотеки в закрытый каталог. Уведомления `LICENSE.txt` и `ThirdPartyNotices.txt`
[включаются из установленного SDK](../../src/BossOfTheDungeons/BossOfTheDungeons.csproj).

В сборку игры входят EF Core и нативная библиотека SQLite для выбранной
платформы. При необходимости задайте `DOTNET_BUNDLE_EXTRACT_BASE_DIR`,
чтобы среда .NET распаковала библиотеки в закрытый каталог пользователя.
Локальные сохранения работают без интернета. У отдельной службы `RelayHost`
нет зависимости от SQLite.

При обновлениях безопасности пересоберите приложение для обеих платформ,
проверьте суммы, уведомления и повторите тесты.

## Работа через интернет

Для постоянной игры оператор запускает свой экземпляр [ретранслятора](../../src/BossOfTheDungeons.Relay/RelayServer.cs)
с ключами, созданными при первом запуске. Для локальной проверки достаточно
`127.0.0.1`. Общедоступного сервера проекта нет. Хост и гости устанавливают
исходящие соединения по WSS. Дополнительный TLS между игроками защищает
команды, уведомления и передачу журнала. [Схема и границы доверия](architecture.md).

Команда `--check-relay АДРЕС --key-file ПУТЬ` воспроизводит обмен хоста
с гостем. Она проверяет авторизацию и путь до собственного игрового
сервера через комнату. Запускайте её с машины хоста. Проверка с самого
сервера не подтверждает доступ с внешней сети.

## Локальные проверки

```sh
dotnet test --project tests/BossOfTheDungeons.Tests -c Release --filter-namespace BossOfTheDungeons.Tests.Network --output Detailed
```

- [Адреса](../../tests/BossOfTheDungeons.Tests/Network/Relay/RelayAddressTests.cs) и
  [ключи](../../tests/BossOfTheDungeons.Tests/Network/Relay/RelayIdentityTests.cs) проверяются
  на ошибки формата, подмену обоих сертификатов, неправильный ключ, истёкший
  срок, смену имени, права файлов и сохранность после перезапуска.
- [Проверки ретранслятора](../../tests/BossOfTheDungeons.Tests/Network/Relay/RelayBrokerTests.cs)
  используют реальные WebSocket поверх TLS. Проверяют разделение комнат,
  одноразовое связывание, двустороннюю передачу, лимиты и освобождение
  подключений при обрыве.
- [Отряд из четырёх](../../tests/BossOfTheDungeons.Tests/Network/SignalR/PartyConnectionTests.cs)
  играет один сценарий напрямую и через ретранслятор. После обрыва ответа
  на покупку герой возвращается и повторяет запрос без второго списания.
  Итог боя и журнал сверяются с [расчётом тех же команд в ядре](architecture.md#как-измерить-отклик-комнаты).
- [Отдельные процессы](../../tests/BossOfTheDungeons.Tests/Network/Processes/PartyProcessTests.Relay.cs)
  передают хост во время боя и восстанавливаются после аварийной остановки
  ретранслятора. В обоих случаях отряд продолжает бой до победы.

## Что проверить на целевых машинах

1. На сервере установите службу по [инструкции](../../deploy/README.md).
   Проверьте запуск под systemd, адрес в журнале, права файлов, сохранение
   адреса после перезапуска и код 0 от `--check-relay` из сети хоста.
2. Запустите поставку Windows x64 и Linux x64 на чистых системах.
   Без доступа в сеть создайте поход, выйдите, проверьте продолжение и
   разбор через `--review` с указанием того же файла SQLite.
   [Запишите бой](../player/saves.md#как-поделиться-боем) в терминале
   на одной системе. Откройте `.botd` в окне на другой системе и сверьте
   по журналу первый ход героя и ответ противника.
   Проверьте LAN без интернета и подключение хоста и гостя через двух
   разных провайдеров за NAT. Сверьте игровой отпечаток и код заявки.
3. Проверьте долгий простой, потерю сети у гостя, паузу и возврат,
   повторную доставку при смене хоста, остановку службы во время боя и
   восстановление с прежней ревизии. Зафиксируйте версии ОС, время входа
   и возврата, результат и состояние журнала. Ключи и приглашения в отчёт
   не включайте.
