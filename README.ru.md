<div align="center">

<img src="docs/logo.png" width="120" alt="PCL Ultra logo" />

[![Organization](https://img.shields.io/badge/org-HuiJui--forge-2ea44f?logo=github&logoColor=white)](https://github.com/HuiJui-forge)
[![Telegram](https://img.shields.io/badge/Telegram-Group-26A5E4?logo=telegram&logoColor=white)](https://t.me/Huijui123)
[![Telegram](https://img.shields.io/badge/Telegram-Channel-26A5E4?logo=telegram&logoColor=white)](https://t.me/HuiJuiSU)
[![QQ](https://img.shields.io/badge/QQ%20Group-Join-12B7F5?logo=tencentqq&logoColor=white)](https://qm.qq.com/q/iEtfx0tE9W)
[![License](https://img.shields.io/badge/license-PCL%20Distribution%20License-orange)](LICENCE)
[![Release](https://img.shields.io/github/v/release/HuiJui-forge/PCL-Ultra?label=release&color=blue)](../../releases)
[![Platform](https://img.shields.io/badge/platform-Windows%2010%20%7C%2011-0078D6?logo=windows&logoColor=white)](#требования)
[![.NET](https://img.shields.io/badge/.NET%20Framework-4.8-512BD4?logo=dotnet&logoColor=white)](#требования)
[![VB.NET](https://img.shields.io/badge/VB.NET-WPF-512BD4?logo=visualstudio&logoColor=white)](https://learn.microsoft.com/dotnet/visual-basic/)
[![Docs](https://img.shields.io/badge/docs-5%20languages-8A2BE2)](#языки)
[![Last commit](https://img.shields.io/github/last-commit/HuiJui-forge/PCL-Ultra?label=last%20commit&color=green)](../../commits)

# PCL Ultra

**Minecraft-лаунчер, пересобранный из официального исходного кода PCL 2.14 и глубоко переработанный**

Это не смена обложки — пересборка + изменения на уровне кода.

[简体中文](README.md) · [English](README.en.md) · [日本語](README.ja.md) · [繁體中文](README.zh-TW.md) · **Русский**

<a href="https://github.com/Meloong-Git/PCL">Upstream PCL</a> · <a href="../../issues">Сообщить об ошибке</a> · <a href="../../issues/new">Предложить функцию</a> · <a href="../../releases">История изменений</a>

</div>

> **Этот перевод относится к версии 2.0.0.** Актуальная версия — **2.1.9**; см. [README.md](README.md) и [docs/RELEASE-2.1.9.md](docs/RELEASE-2.1.9.md).



## Версия 2.0.0

[Релиз и загрузка](https://github.com/HuiJui-forge/PCL-Ultra/releases/tag/v2.0.0) · [Подробности](docs/RELEASE-2.0.0.md)

Добавлены локальные обои PNG/JPEG/GIF/MP4, прозрачность карточек, боковой панели и заголовка, автосохранение оформления, выбор встроенного или системного шрифта и переносимые схемы. Доступны поиск по 160 акцентным палитрам, 120 сочетаний анимаций, просмотр диагностической сводки и экспорт хешей модов. Пакетная загрузка Modrinth проверяет точную версию игры, загрузчик и обязательные зависимости; файлы проверяются по хешам и не заменяют существующие.

Интерфейс преимущественно китайский. Полная тёмная тема, размытие рабочего стола, переработка всех страниц и полная проверка входа/запуска игры не завершены. Изображения ниже относятся к старой версии: [рендеры V2](docs/screenshots/v2), [границы проверки](docs/VALIDATION-2.0.md).

![Стеклянный док в заголовке — текст темнеет только там, где его накрывает ползунок](docs/screenshots/screenshot-06-dock-cover.png)

---

## Что это

PCL Ultra — глубокая кастомизация [PCL](https://github.com/Meloong-Git/PCL) (Plain Craft Launcher):

- **Сохранены все функции оригинала**: загрузка, запуск, управление версиями, моды, сборки, ресурспаки, шейдеры…
- **Переработана навигация в заголовке**: стеклянный док — клики, перетаскивание, привязка при отпускании, попиксельная подсветка
- **Новая панель Ultra**: тема, производительность, прокси, свой фон, аккаунт, проверка сети, ускорение загрузки
- **Глобальная переработка интерфейса**: карточки, списки, кнопки, поля ввода, выпадающие списки, полосы прокрутки
- **Система тем**: синяя по умолчанию / холодный циан / тёплый оранжевый / нейтральная

## Скриншоты

| Страница запуска | Страница загрузки |
|---|---|
| ![Запуск](docs/screenshots/screenshot-01-launch.png) | ![Загрузка](docs/screenshots/screenshot-02-download.png) |

| Панель Ultra | Настройки |
|---|---|
| ![Ultra](docs/screenshots/screenshot-03-ultra.png) | ![Настройки](docs/screenshots/screenshot-04-settings.png) |

| Док (в покое) | Док (перетаскивание · половина накрыта) |
|---|---|
| ![Док](docs/screenshots/screenshot-05-dock.png) | ![Док с накрытием](docs/screenshots/screenshot-06-dock-cover.png) |

## Возможности

### Стеклянный док (навигация в заголовке)

| Возможность | Описание |
|---|---|
| Стеклянная капсула | Полупрозрачная стеклянная полоса в заголовке: обводка, блик сверху, холодная тень |
| Многослойный ползунок | Градиент + верхний блик + тонкая обводка + холодная тень; фон просвечивает |
| Попиксельная подсветка | Текст темнеет только там, где его реально накрывает ползунок, а не весь пункт заранее |
| Клик для перехода | Клик по любому пункту открывает страницу |
| Следование за курсором | Зажмите ползунок и тяните — он следует за указателем |
| Привязка при отпускании | Отпускание привязывает к ближайшему пункту и переключает; работает и за краями дока |
| Безопасный откат | Всё обёрнуто в `Try`; при любой ошибке возвращается исходная навигация, без падений и пустоты |
| Синхронизация | Переход кнопкой «назад» или иначе автоматически двигает ползунок |

Реализация: каждый пункт содержит два слоя (белый и тёмный текст); тёмный слой обрезается
прямоугольником ползунка и обновляется каждый кадр; слой текста лежит выше ползунка, поэтому
накрытая часть темнеет, а остальная остаётся белой.

### Панель Ultra

- Шестиугольный радар + полоса данных (версии / моды / Java / оценка)
- Проверка четырёх источников сети (Cloudflare / Modrinth / Mojang / BMCLAPI)
- Ускорение загрузки (потоки / источник / лимит скорости)
- Переключение темы, прокси лаунчера, аккаунт, свой фон
- Слой «язык закo» (обратимый, сохраняется)

### Глобальный интерфейс

- Карточки: радиус 12, лёгкий вертикальный градиент, обводка 1px, каскадное появление
- Строки списков: высота 70, иконка 54 с радиусом 10, вложенная капсула при наведении
- Кнопки / поля ввода / выпадающие списки / полосы прокрутки: радиус 7 / 6 / 8 / 4
- Токены анимации: шесть длительностей + три кривые ускорения

## Требования

| Пункт | Требование |
|---|---|
| ОС | Windows 10 / 11 (x64) |
| Среда | .NET Framework 4.8 (входит в Win10/11) |
| Сборка | Visual Studio 2022/2026 (.NET desktop) + .NET SDK |

## Загрузка

Скачайте `PCL-Ultra-<версия>.zip` в разделе [Releases](../../releases), распакуйте и запустите `PCL Ultra.exe`.

## Сборка из исходников

```powershell
# 1. Восстановить зависимости PCLCS
dotnet restore PCLCS\PCLCS.csproj

# 2. Собрать основной проект через MSBuild
msbuild "Plain Craft Launcher 2\Plain Craft Launcher 2.vbproj" -p:Configuration=Release

# 3. Результат
# "Plain Craft Launcher 2\bin\PCL Ultra.exe"
```

> `MeloongCore` — подмодуль (см. `.gitmodules`), его исходники уже включены в репозиторий.
> Для отдельного обновления клонируйте https://github.com/Meloong-Git/MeloongCore .

## Структура проекта

```
├─ Plain Craft Launcher 2/     # основной проект (VB.NET / WPF)
│  ├─ Controls/                # свои элементы управления (включая UltraDock.vb)
│  ├─ Pages/                   # страницы
│  ├─ Modules/                 # модули (включая ModUltra*.vb)
│  └─ ...
├─ PCLCS/                      # вспомогательная библиотека C#
├─ MeloongCore/                # общая библиотека upstream
├─ patches/                    # патчи версий upstream
└─ docs/screenshots/           # скриншоты
```

## Технические заметки

- **Иконки**: системные векторные глифы `Segoe Fluent Icons` (запасной `Segoe MDL2 Assets`), без ручных Path.
- **О ModernWpf**: его `SymbolIcon` — это те же системные шрифты иконок; подключение dll на 7,5 МБ и слияние
  словарей ресурсов перехватило бы стили всех элементов приложения. Поэтому берём только «системный шрифт
  иконок + кривые Fluent», без зависимости времени выполнения.
- **Почему свой контейнер**: ни одна готовая UI-библиотека не даёт «капсулу внутри 48-пиксельного заголовка» —
  в HandyControl нет сегментированного контрола, Wpf.Ui требует net6+, а NavigationView в ModernWpf — это боковая панель.

## Известные ограничения

- Тёмной темы пока нет (нужна переработка семантической палитры)
- Перекомпоновка страниц выполнена не полностью
- Менеджер аккаунтов только на уровне представления (без добавления/изменения/удаления и привязки)
- Для входа Microsoft нужен свой Client ID, для CurseForge — свой API-ключ (ограничение upstream)
- Настройка «скрыть функции» не скрывает пункты дока (по умолчанию выключена)

## Сообщество

- Telegram-группа: https://t.me/Huijui123
- Telegram-канал: https://t.me/HuiJuiSU
- QQ-группа (бета-тест): https://qm.qq.com/q/iEtfx0tE9W
- GitHub Issues: [сообщить здесь](../../issues)

## Языки

- [简体中文](README.md)
- [English](README.en.md)
- [日本語](README.ja.md)
- [繁體中文](README.zh-TW.md)
- [Русский](README.ru.md)

## Авторы и лицензия

- Upstream: [Meloong-Git/PCL](https://github.com/Meloong-Git/PCL) (см. [LICENCE](LICENCE))
- Зависимость: [Meloong-Git/MeloongCore](https://github.com/Meloong-Git/MeloongCore)
- Шрифты иконок: `Segoe Fluent Icons` / `Segoe MDL2 Assets` (системные шрифты Windows)
- Этот форк: [HuiJui-forge](https://github.com/HuiJui-forge)

Проект следует лицензии upstream (см. [LICENCE](LICENCE)). Права на PCL принадлежат его авторам.
