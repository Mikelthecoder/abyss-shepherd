# Abyss Shepherd

Курсовой проект по дисциплине «Методы оптимизации игровых проектов», трек А. Маказа Эдмайр Тариро, группа 231-337.

Манта ведёт косяк рыб между пятью источниками и защищает его от акул. 17 методов оптимизации включаются и настраиваются на игровом экране, метод 18 (настройки сборки) показан там же на карточке.

| Показатель (среднее) | До | После |
|---|---|---|
| Время кадра, мс | 109 | 3,31 |
| Процессор, главный поток, мс | 108 | 3,20 |
| Мусор за кадр, КБ | 646 | 0,06 |
| Видеокарта, мс | 15,5 | 2,98 |
| Пакеты отрисовки (Batches) | 3792 | 261 |
| Пик памяти процесса, МБ | 793 | 401 |
| Загрузка сцены, мс | 2237 | 877 |
| До первого кадра, мс | 4049 | 1352 |
| Запуск до начала игры, мс | 4049 | 2037 |
| Размер сборки, МБ | 197 | 77,7 |

Релизные сборки, 1500 рыб, один маршрут, 5 проходов и 7 запусков. Мусор измерен на сборках для разработчиков, 3 прохода.

[Видеозащита](https://disk.yandex.ru/i/AYwxSxcMXweXxw) · [Пояснительная записка](Пояснительная_записка_Маказа_231-337.pdf) · [Презентация](Презентация_Маказа_231-337.pptx) · [Сборки](https://github.com/Mikelthecoder/abyss-shepherd/releases)

## Состав

| Папка или файл | Содержание |
|---|---|
| `AbyssShepherd` | проект Unity 6000.2.10f1 |
| `Builds/Before`, `Builds/After` | сборки до и после оптимизации: [Releases](https://github.com/Mikelthecoder/abyss-shepherd/releases), `AbyssShepherd_Before.zip` и `AbyssShepherd_After.zip` |
| `Data` | результаты измерений; `*_dev` содержит запись Unity Profiler (`.raw`) и снимок Memory Profiler (`.snap`), они тоже в Releases, `Profiling_raw_snap.zip` |
| `Report` | скрипты записки, графиков и презентации |
| `Tools` | подготовка текстур и архива для сдачи |

## Состояния проекта

```
git checkout before   # исходная версия
git checkout after    # оптимизированная версия
git log --oneline     # одно изменение на коммит
```

Сборка: метод `AbyssBuilder.BuildCLI` в `Assets/Editor`, результат в `Builds`.

## Управление

| Клавиша | Действие |
|---|---|
| W A S D, Пробел, C | движение, подъём, погружение |
| Shift | ускорение |
| E / F | зов косяка / вспышка против акул |
| G | автопилот |
| Tab | исходное состояние или выбранный набор методов |
| P | замер за 2 секунды |
| R | перезапуск |
| Правая кнопка мыши, колесо | камера |

## Повторение измерений

```
AbyssShepherd.exe -bench run      -tag _1 -out <папка>
AbyssShepherd.exe -bench startup  -tag _all -out <папка>
AbyssShepherd.exe -bench stages   -tag _1 -out <папка>    # также ablation, scale, sweep
AbyssShepherd.exe -bench capture  -tag _after -out <папка>  # только Development Build
AbyssShepherd.exe -bench uitest
```

`python Report/build.py` строит записку, `python Report/presentation.py` презентацию (нужны python-docx, python-pptx, matplotlib, pywin32, Microsoft Word). Команды перезаписывают DOCX, PDF и PPTX вместе с ручными правками.

Архив для сдачи: `python Tools/pack.py`, результат в папке `Сдача`.
