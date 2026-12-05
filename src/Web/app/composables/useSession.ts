import type { Session } from '~/types'

interface Claims { sub: string; email: string; role?: string | string[] }

const STORAGE_KEY = 'expense-session'

// Oturum sessionStorage'da: sayfa yenilenince korunur, sekme kapanınca silinir.
// Her sekme ayrı kullanıcı olabilir (demo için personel, HR, Admin yan yana).
export function useSession() {
  const session = useState<Session | null>('session', restore)

  const claims = computed<Claims | null>(() => session.value ? decode(session.value.accessToken) : null)
  const roles = computed(() => ([] as string[]).concat(claims.value?.role ?? []))
  const isApprover = computed(() => roles.value.includes('HR') || roles.value.includes('Admin'))

  function setSession(value: Session | null) {
    session.value = value
    try {
      if (value) sessionStorage.setItem(STORAGE_KEY, JSON.stringify(value))
      else sessionStorage.removeItem(STORAGE_KEY)
    } catch { /* depolama kapalıysa oturum sadece bellekte kalır */ }
  }

  return { session, claims, roles, isApprover, setSession }
}

function restore(): Session | null {
  try {
    const saved = JSON.parse(sessionStorage.getItem(STORAGE_KEY) ?? 'null') as Session | null
    return saved && new Date(saved.expiresAt) > new Date() ? saved : null
  } catch {
    return null
  }
}

function decode(token: string): Claims {
  const payload = token.split('.')[1]!.replace(/-/g, '+').replace(/_/g, '/')
  return JSON.parse(atob(payload)) as Claims
}
