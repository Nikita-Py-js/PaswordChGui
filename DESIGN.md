---
name: PaswordCh
description: Компактный интерфейс WPF для смены паролей в Windows.
colors:
  accent: "#00695F"
  canvas: "#FFFFFF"
  panel: "#F0F6F5"
  line: "#DBE6E4"
  ink: "#172F35"
  muted: "#50656B"
  action: "#E7EFEE"
  on-accent: "#FFFFFF"
  selected: "#DCF4EE"
typography:
  heading:
    fontFamily: "Segoe UI"
    fontSize: "27px"
    fontWeight: 600
  value:
    fontFamily: "Segoe UI"
    fontSize: "19px"
    fontWeight: 600
  body:
    fontFamily: "Segoe UI"
    fontSize: "14px"
    fontWeight: 400
  caption:
    fontFamily: "Segoe UI"
    fontSize: "12px"
    fontWeight: 400
  password:
    fontFamily: "Consolas"
    fontSize: "14px"
    fontWeight: 400
rounded:
  control: "8px"
  checkbox: "3px"
spacing:
  row: "9px"
  gutter: "22px"
components:
  button-primary:
    backgroundColor: "{colors.accent}"
    textColor: "{colors.on-accent}"
    padding: "10px 16px"
    rounded: "{rounded.control}"
  button-secondary:
    backgroundColor: "{colors.action}"
    textColor: "{colors.ink}"
    padding: "10px 16px"
    rounded: "{rounded.control}"
  button-flat:
    textColor: "{colors.muted}"
    padding: "8px 10px"
    rounded: "{rounded.control}"
  search:
    backgroundColor: "{colors.panel}"
    textColor: "{colors.ink}"
    padding: "0 12px"
    rounded: "{rounded.control}"
  tab:
    textColor: "{colors.accent}"
    padding: "13px"
  row:
    backgroundColor: "{colors.selected}"
    textColor: "{colors.accent}"
    padding: "9px 10px"
---

# PaswordCh — светлый справочник

Слева расположены разделы и профиль, в центре — поиск и список пользователей. Справа менеджер проверяет выбор независимо от фильтра. Сотрудник видит свою учётную запись и описание последствий смены пароля.

## Компоновка

Навигация занимает 188 единиц WPF, область выбора — 214. Центральная колонка растягивается вместе с окном. Минимальный размер окна 850 × 550. Список выбранных записей и основной список прокручиваются независимо.

## Состояния

Выбранные строки получают мятный фон и отмеченный флажок. Защищённые записи подписаны и недоступны для выбора. Счётчик учитывает записи вне текущего поиска. Нажатие пробела на строке переключает отметку.

## Типографика и цвет

Для интерфейса используется Segoe UI. Логин располагается над почтой и выделяется полужирным начертанием. Основной текст тёмный, акцент бирюзовый. Успех и ошибки сопровождаются текстом. Исходные стили находятся в PaswordChGui/styles/Colors.xaml.
