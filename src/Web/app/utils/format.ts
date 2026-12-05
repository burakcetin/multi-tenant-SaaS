export const STATUS_LABELS: Record<string, string> = {
  Draft: 'Taslak', Pending: 'Onay bekliyor', Approved: 'Onaylandı', Rejected: 'Reddedildi'
}

export const ROLE_LABELS: Record<string, string> = { Personnel: 'Personel', HR: 'HR', Admin: 'Admin' }

export const CATEGORY_LABELS: Record<string, string> = {
  Travel: 'Seyahat', Supplies: 'Malzeme', Training: 'Eğitim', Other: 'Diğer'
}

export const formatMoney = (value: number, currency: string) =>
  `${value.toLocaleString('tr-TR', { minimumFractionDigits: 2, maximumFractionDigits: 2 })} ${currency}`

export const formatDate = (value: string) =>
  new Date(value).toLocaleString('tr-TR', { dateStyle: 'short', timeStyle: 'short' })
