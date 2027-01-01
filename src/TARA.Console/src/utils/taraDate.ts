import { ref } from 'vue'

export type TaraDateInputType = 'date' | 'datetime-local'
export type TaraCalendar = 'jalali' | 'gregorian'

export interface TaraJalaliParts {
  jy: number
  jm: number
  jd: number
}

export interface TaraGregorianParts {
  gy: number
  gm: number
  gd: number
}

export interface TaraCalendarCell {
  key: string
  date: Date
  day: number
  month: number
  year: number
  inCurrentMonth: boolean
  isToday: boolean
}

export const activeTaraLocale = ref('fa')
export const JALALI_MONTHS_FA = [
  'فروردین',
  'اردیبهشت',
  'خرداد',
  'تیر',
  'مرداد',
  'شهریور',
  'مهر',
  'آبان',
  'آذر',
  'دی',
  'بهمن',
  'اسفند',
]
export const GREGORIAN_MONTHS_EN = [
  'January',
  'February',
  'March',
  'April',
  'May',
  'June',
  'July',
  'August',
  'September',
  'October',
  'November',
  'December',
]
export const WEEKDAYS_FA = ['ش', 'ی', 'د', 'س', 'چ', 'پ', 'ج']
export const WEEKDAYS_EN = ['Su', 'Mo', 'Tu', 'We', 'Th', 'Fr', 'Sa']

const PERSIAN_DIGITS = '۰۱۲۳۴۵۶۷۸۹'
const ARABIC_DIGITS = '٠١٢٣٤٥٦٧٨٩'

export function setTaraDateLocale(locale?: string | null) {
  activeTaraLocale.value = locale && locale.toLowerCase().startsWith('fa') ? 'fa' : (locale || 'fa')
}

export function isPersianLocale(locale = activeTaraLocale.value) {
  return locale.toLowerCase().startsWith('fa')
}

export function toLocaleDigits(value: string | number, locale = activeTaraLocale.value) {
  const text = String(value)
  if (!isPersianLocale(locale))
    return text
  return text.replace(/[0-9]/g, digit => PERSIAN_DIGITS[Number(digit)])
}

export function normalizeDigits(value: string) {
  return value
    .replace(/[۰-۹]/g, digit => String(PERSIAN_DIGITS.indexOf(digit)))
    .replace(/[٠-٩]/g, digit => String(ARABIC_DIGITS.indexOf(digit)))
}

function pad2(value: number) {
  return String(value).padStart(2, '0')
}

function isValidGregorianDate(gy: number, gm: number, gd: number) {
  if (!Number.isInteger(gy) || !Number.isInteger(gm) || !Number.isInteger(gd))
    return false
  if (gm < 1 || gm > 12 || gd < 1)
    return false
  const days = new Date(gy, gm, 0).getDate()
  return gd <= days
}

export function gregorianToJalali(gy: number, gm: number, gd: number): TaraJalaliParts {
  const gDaysInMonth = [0, 31, 59, 90, 120, 151, 181, 212, 243, 273, 304, 334]
  let jy = gy <= 1600 ? 0 : 979
  let days = 0
  gy -= gy <= 1600 ? 621 : 1600
  const gy2 = gm > 2 ? gy + 1 : gy
  days = 365 * gy + Math.floor((gy2 + 3) / 4) - Math.floor((gy2 + 99) / 100) + Math.floor((gy2 + 399) / 400) - 80 + gd + gDaysInMonth[gm - 1]
  jy += 33 * Math.floor(days / 12053)
  days %= 12053
  jy += 4 * Math.floor(days / 1461)
  days %= 1461
  if (days > 365) {
    jy += Math.floor((days - 1) / 365)
    days = (days - 1) % 365
  }
  const jm = days < 186 ? 1 + Math.floor(days / 31) : 7 + Math.floor((days - 186) / 30)
  const jd = 1 + (days < 186 ? days % 31 : (days - 186) % 30)
  return { jy, jm, jd }
}

export function jalaliToGregorian(jy: number, jm: number, jd: number): TaraGregorianParts {
  let gy = jy <= 979 ? 621 : 1600
  jy -= jy <= 979 ? 0 : 979
  let days = 365 * jy + Math.floor(jy / 33) * 8 + Math.floor(((jy % 33) + 3) / 4) + 78 + jd + (jm < 7 ? (jm - 1) * 31 : (jm - 7) * 30 + 186)
  gy += 400 * Math.floor(days / 146097)
  days %= 146097
  if (days > 36524) {
    gy += 100 * Math.floor(--days / 36524)
    days %= 36524
    if (days >= 365)
      days++
  }
  gy += 4 * Math.floor(days / 1461)
  days %= 1461
  if (days > 365) {
    gy += Math.floor((days - 1) / 365)
    days = (days - 1) % 365
  }
  let gd = days + 1
  const salA = [0, 31, (gy % 4 === 0 && gy % 100 !== 0) || gy % 400 === 0 ? 29 : 28, 31, 30, 31, 30, 31, 31, 30, 31, 30, 31]
  let gm = 0
  for (gm = 1; gm <= 12; gm++) {
    if (gd <= salA[gm])
      break
    gd -= salA[gm]
  }
  return { gy, gm, gd }
}

export function jalaliMonthLength(jy: number, jm: number) {
  if (jm <= 6)
    return 31
  if (jm <= 11)
    return 30
  const start = jalaliToGregorian(jy, 1, 1)
  const next = jalaliToGregorian(jy + 1, 1, 1)
  const startDate = new Date(start.gy, start.gm - 1, start.gd)
  const nextDate = new Date(next.gy, next.gm - 1, next.gd)
  const days = Math.round((nextDate.getTime() - startDate.getTime()) / 86400000)
  return days === 366 ? 30 : 29
}

export function isValidJalaliDate(jy: number, jm: number, jd: number) {
  if (!Number.isInteger(jy) || !Number.isInteger(jm) || !Number.isInteger(jd))
    return false
  if (jy < 1 || jm < 1 || jm > 12 || jd < 1)
    return false
  return jd <= jalaliMonthLength(jy, jm)
}

function makeLocalDate(gy: number, gm: number, gd: number, hours = 0, minutes = 0, seconds = 0) {
  if (!isValidGregorianDate(gy, gm, gd))
    return null
  const date = new Date(gy, gm - 1, gd, hours, minutes, seconds)
  if (date.getFullYear() !== gy || date.getMonth() !== gm - 1 || date.getDate() !== gd)
    return null
  return date
}

export function parseTaraDate(value: unknown): Date | null {
  if (value === null || value === undefined || value === '')
    return null
  if (value instanceof Date)
    return Number.isNaN(value.getTime()) ? null : new Date(value.getTime())
  if (typeof value === 'number') {
    const date = new Date(value)
    return Number.isNaN(date.getTime()) ? null : date
  }
  if (typeof value !== 'string')
    return null

  const raw = normalizeDigits(value.trim())
  if (!raw)
    return null

  let match = /^(\d{4})-(\d{1,2})-(\d{1,2})$/.exec(raw)
  if (match)
    return makeLocalDate(Number(match[1]), Number(match[2]), Number(match[3]))

  match = /^(\d{4})-(\d{1,2})-(\d{1,2})[T ](\d{1,2}):(\d{1,2})(?::(\d{1,2}))?(?:\.\d+)?$/.exec(raw)
  if (match) {
    return makeLocalDate(
      Number(match[1]),
      Number(match[2]),
      Number(match[3]),
      Number(match[4]),
      Number(match[5]),
      Number(match[6] ?? 0),
    )
  }

  const date = new Date(value)
  return Number.isNaN(date.getTime()) ? null : date
}

export function getTaraCalendarForLocale(locale = activeTaraLocale.value): TaraCalendar {
  return isPersianLocale(locale) ? 'jalali' : 'gregorian'
}

export function formatTaraDate(
  value: unknown,
  locale = activeTaraLocale.value,
  options: { long?: boolean } = {},
) {
  if (value === null || value === undefined || value === '')
    return ''
  const date = parseTaraDate(value)
  if (!date)
    return typeof value === 'string' ? value : ''
  if (isPersianLocale(locale)) {
    const jalali = gregorianToJalali(date.getFullYear(), date.getMonth() + 1, date.getDate())
    if (options.long)
      return toLocaleDigits(`${jalali.jd} ${JALALI_MONTHS_FA[jalali.jm - 1]} ${jalali.jy}`, locale)
    return toLocaleDigits(`${jalali.jy}/${pad2(jalali.jm)}/${pad2(jalali.jd)}`, locale)
  }
  if (options.long)
    return `${GREGORIAN_MONTHS_EN[date.getMonth()]} ${date.getDate()}, ${date.getFullYear()}`
  return `${date.getFullYear()}-${pad2(date.getMonth() + 1)}-${pad2(date.getDate())}`
}

export function formatTaraTime(
  value: unknown,
  locale = activeTaraLocale.value,
  options: { seconds?: boolean } = {},
) {
  const date = parseTaraDate(value)
  if (!date)
    return ''
  const base = `${pad2(date.getHours())}:${pad2(date.getMinutes())}`
  const withSeconds = options.seconds ? `${base}:${pad2(date.getSeconds())}` : base
  return toLocaleDigits(withSeconds, locale)
}

export function formatTaraDateTime(
  value: unknown,
  locale = activeTaraLocale.value,
  options: { seconds?: boolean, long?: boolean } = {},
) {
  if (value === null || value === undefined || value === '')
    return ''
  const date = parseTaraDate(value)
  if (!date)
    return typeof value === 'string' ? value : ''
  const datePart = formatTaraDate(date, locale, { long: options.long })
  const timePart = formatTaraTime(date, locale, { seconds: options.seconds ?? true })
  return `${datePart} ${timePart}`
}

export function toTaraLocalInput(date: Date, type: TaraDateInputType = 'datetime-local') {
  const datePart = `${date.getFullYear()}-${pad2(date.getMonth() + 1)}-${pad2(date.getDate())}`
  if (type === 'date')
    return datePart
  return `${datePart}T${pad2(date.getHours())}:${pad2(date.getMinutes())}`
}

export function formatTaraLocalValue(
  value: unknown,
  locale = activeTaraLocale.value,
  type: TaraDateInputType = 'datetime-local',
) {
  if (value === null || value === undefined || value === '')
    return ''
  const date = parseTaraDate(value)
  if (!date)
    return typeof value === 'string' ? value : ''
  if (type === 'date')
    return formatTaraDate(date, locale)
  return `${formatTaraDate(date, locale)} ${formatTaraTime(date, locale, { seconds: false })}`
}

export function parseTaraTypedInput(
  text: string,
  locale = activeTaraLocale.value,
  type: TaraDateInputType = 'datetime-local',
): { date: Date, value: string } | null {
  const raw = normalizeDigits(String(text ?? '').trim())
  if (!raw)
    return null
  const match = /^(\d{4})[-/](\d{1,2})[-/](\d{1,2})(?:[T\s](\d{1,2}):(\d{1,2})(?::\d{1,2})?)?$/.exec(raw)
  if (!match)
    return null
  let gy = Number(match[1])
  let gm = Number(match[2])
  let gd = Number(match[3])
  const hours = match[4] !== undefined ? Number(match[4]) : 0
  const minutes = match[5] !== undefined ? Number(match[5]) : 0
  const useJalali = isPersianLocale(locale) && gy < 1700
  if (useJalali) {
    if (!isValidJalaliDate(gy, gm, gd))
      return null
    const converted = jalaliToGregorian(gy, gm, gd)
    gy = converted.gy
    gm = converted.gm
    gd = converted.gd
  }
  const date = makeLocalDate(gy, gm, gd, hours, minutes, 0)
  if (!date)
    return null
  return { date, value: toTaraLocalInput(date, type) }
}

export function getTaraPartsForCalendar(date: Date, calendar: TaraCalendar) {
  if (calendar === 'jalali') {
    const parts = gregorianToJalali(date.getFullYear(), date.getMonth() + 1, date.getDate())
    return { year: parts.jy, month: parts.jm, day: parts.jd }
  }
  return { year: date.getFullYear(), month: date.getMonth() + 1, day: date.getDate() }
}

export function getTaraTodayParts(calendar: TaraCalendar, today = new Date()) {
  return getTaraPartsForCalendar(today, calendar)
}

export function getTaraMonthLength(year: number, month: number, calendar: TaraCalendar) {
  if (calendar === 'jalali')
    return jalaliMonthLength(year, month)
  return new Date(year, month, 0).getDate()
}

export function shiftTaraMonth(year: number, month: number, delta: number) {
  const total = year * 12 + (month - 1) + delta
  const newYear = Math.floor(total / 12)
  const newMonth = ((total % 12) + 12) % 12 + 1
  return { year: newYear, month: newMonth }
}

export function getTaraMonthTitle(year: number, month: number, locale = activeTaraLocale.value, calendar = getTaraCalendarForLocale(locale)) {
  if (calendar === 'jalali')
    return toLocaleDigits(`${JALALI_MONTHS_FA[month - 1]} ${year}`, locale)
  return `${GREGORIAN_MONTHS_EN[month - 1]} ${year}`
}

export function getTaraWeekdayLabels(locale = activeTaraLocale.value) {
  return isPersianLocale(locale) ? [...WEEKDAYS_FA] : [...WEEKDAYS_EN]
}

export function isSameTaraDay(left: Date | null, right: Date | null) {
  if (!left || !right)
    return false
  return left.getFullYear() === right.getFullYear()
    && left.getMonth() === right.getMonth()
    && left.getDate() === right.getDate()
}

export function getTaraCalendarCells(
  year: number,
  month: number,
  locale = activeTaraLocale.value,
  today = new Date(),
): TaraCalendarCell[] {
  const calendar = getTaraCalendarForLocale(locale)
  let firstDay: Date
  let offset = 0

  if (calendar === 'jalali') {
    const gregorian = jalaliToGregorian(year, month, 1)
    firstDay = new Date(gregorian.gy, gregorian.gm - 1, gregorian.gd)
    offset = (firstDay.getDay() + 1) % 7
  }
  else {
    firstDay = new Date(year, month - 1, 1)
    offset = firstDay.getDay()
  }

  const start = new Date(firstDay.getFullYear(), firstDay.getMonth(), firstDay.getDate() - offset)
  const cells: TaraCalendarCell[] = []
  for (let index = 0; index < 42; index++) {
    const cellDate = new Date(start.getFullYear(), start.getMonth(), start.getDate() + index)
    let cellYear: number
    let cellMonth: number
    let cellDay: number
    if (calendar === 'jalali') {
      const jalali = gregorianToJalali(cellDate.getFullYear(), cellDate.getMonth() + 1, cellDate.getDate())
      cellYear = jalali.jy
      cellMonth = jalali.jm
      cellDay = jalali.jd
    }
    else {
      cellYear = cellDate.getFullYear()
      cellMonth = cellDate.getMonth() + 1
      cellDay = cellDate.getDate()
    }
    cells.push({
      key: `${cellYear}-${cellMonth}-${index}-${cellDate.getTime()}`,
      date: cellDate,
      day: cellDay,
      month: cellMonth,
      year: cellYear,
      inCurrentMonth: cellYear === year && cellMonth === month,
      isToday: isSameTaraDay(cellDate, today),
    })
  }
  return cells
}

export function formatTaraNumber(value: number, locale = activeTaraLocale.value) {
  if (!isPersianLocale(locale))
    return value.toLocaleString('en-US')
  return toLocaleDigits(value.toLocaleString('en-US'), locale)
}
