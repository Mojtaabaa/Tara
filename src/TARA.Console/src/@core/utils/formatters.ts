import { isToday } from './helpers'
import { activeTaraLocale, formatTaraDate, formatTaraTime } from '@/utils/taraDate'

export const avatarText = (value: string) => {
  if (!value)
    return ''
  const nameArray = value.split(' ')

  return nameArray.map(word => word.charAt(0).toUpperCase()).join('')
}

// TODO: Try to implement this: https://twitter.com/fireship_dev/status/1565424801216311297
export const kFormatter = (num: number) => {
  const regex = /\B(?=(\d{3})+(?!\d))/g

  return Math.abs(num) > 9999 ? `${Math.sign(num) * +((Math.abs(num) / 1000).toFixed(1))}k` : Math.abs(num).toFixed(0).replace(regex, ',')
}

/**
 * Format and return date in the active language calendar (Jalali for fa, Gregorian for en).
 */
export const formatDate = (value: string, _formatting: Intl.DateTimeFormatOptions = { month: 'short', day: 'numeric', year: 'numeric' }) => {
  if (!value)
    return value

  return formatTaraDate(value, activeTaraLocale.value)
}

/**
 * Return short human friendly month representation of date in the active language calendar.
 * For fa this is a Jalali date; for en a Gregorian date; today's date can show time only.
 */
export const formatDateToMonthShort = (value: string, toTimeForCurrentDay = true) => {
  const date = new Date(value)
  if (toTimeForCurrentDay && isToday(date))
    return formatTaraTime(date, activeTaraLocale.value, { seconds: false })

  return formatTaraDate(date, activeTaraLocale.value)
}

export const prefixWithPlus = (value: number) => value > 0 ? `+${value}` : value
