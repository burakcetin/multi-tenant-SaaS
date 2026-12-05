import * as signalR from '@microsoft/signalr'
import type { AppNotification } from '~/types'

let connection: signalR.HubConnection | null = null
let audio: AudioContext | null = null

// Canlı bildirimler. Bağlantı aktif şirketin token'ıyla kurulur; şirket değişince start() yeniden çağrılır,
// liste ve bağlantı sıfırdan kurulur. Böylece iki şirketin bildirimi aynı ekranda karışmaz.
export function useLiveNotifications() {
  const config = useRuntimeConfig().public
  const { session } = useSession()
  const api = useApi()

  const connected = useState('live-connected', () => false)
  const items = useState<AppNotification[]>('live-items', () => [])
  const unseen = useState('live-unseen', () => 0)
  const tenantCounts = useState<Record<string, number>>('tenant-counts', () => ({}))
  // Bildirim geldiğinde artar; açık listeler bunu izleyip kendini yeniler.
  const lastReceived = useState('live-last-received', () => 0)
  // Şirkete eklenme / rol değişikliği: token'daki şirket listesi ve roller eskidi, tekrar giriş istenir.
  const reloginMessage = useState<string | null>('relogin-message', () => null)

  async function start() {
    await stop()
    unseen.value = 0
    reloginMessage.value = null
    items.value = await api.notifications<AppNotification[]>('/api/notifications').catch(() => [])

    connection = new signalR.HubConnectionBuilder()
      .withUrl(`${config.notificationApi}/hubs/notifications`, { accessTokenFactory: () => session.value?.accessToken ?? '' })
      .withAutomaticReconnect()
      .build()

    connection.on('notification', (notification: AppNotification) => {
      items.value = [{ ...notification, isNew: true }, ...items.value]
      unseen.value++
      lastReceived.value = Date.now()
      if (RELOGIN_TYPES.includes(notification.type)) reloginMessage.value = notification.message
      beep()
    })
    connection.onreconnecting(() => { connected.value = false })
    connection.onreconnected(() => { connected.value = true })
    connection.onclose(() => { connected.value = false })

    try {
      await connection.start()
      connected.value = true
    } catch {
      connected.value = false
    }
  }

  async function stop() {
    await connection?.stop()
    connection = null
    connected.value = false
  }

  async function markSeen() {
    unseen.value = 0
    await api.notifications('/api/notifications/seen', { method: 'POST' }).catch(() => undefined)
    await refreshTenantCounts()
  }

  // Diğer şirketlerdeki okunmamış sayıları (sadece sayı; içerik gelmez).
  async function refreshTenantCounts() {
    if ((session.value?.tenants.length ?? 0) < 2) return
    const counts = await api.notifications<{ tenantId: string; unread: number }[]>('/api/notifications/unread-counts')
      .catch(() => null)
    if (counts) tenantCounts.value = Object.fromEntries(counts.map(c => [c.tenantId, c.unread]))
  }

  return { connected, items, unseen, tenantCounts, lastReceived, reloginMessage, start, stop, markSeen, refreshTenantCounts }
}

const RELOGIN_TYPES = ['UserAddedToTenant', 'UserRolesChanged']

// Tarayıcılar sesi ancak bir kullanıcı etkileşiminden sonra çalar.
export function unlockAudio() {
  audio ??= new AudioContext()
}

// Kısa bip: 880 Hz, 0,25 sn.
function beep() {
  if (!audio) return
  const osc = audio.createOscillator()
  const gain = audio.createGain()
  osc.frequency.value = 880
  gain.gain.setValueAtTime(0.15, audio.currentTime)
  gain.gain.exponentialRampToValueAtTime(0.001, audio.currentTime + 0.25)
  osc.connect(gain).connect(audio.destination)
  osc.start()
  osc.stop(audio.currentTime + 0.25)
}
