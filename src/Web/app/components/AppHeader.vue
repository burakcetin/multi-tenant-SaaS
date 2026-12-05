<script setup lang="ts">
import type { Session } from '~/types'

const { session, claims, roles, setSession } = useSession()
const live = useLiveNotifications()
const api = useApi()
const grafanaUrl = useRuntimeConfig().public.grafana

const tenantCode = ref(session.value?.tenant.code ?? '')
watch(() => session.value?.tenant.code, code => { tenantCode.value = code ?? '' })

// Diğer şirketlerde okunmamış bildirim varsa adının yanında parantez içinde; yoksa gösterilmez.
function label(t: { id: string; name: string }) {
  const unread = t.id === session.value?.tenant.id ? 0 : (live.tenantCounts.value[t.id] ?? 0)
  return unread > 0 ? `${t.name} (${unread})` : t.name
}

async function switchTenant() {
  try {
    setSession(await api.expenses<Session>('/api/auth/switch-tenant', { method: 'POST', body: { tenantCode: tenantCode.value } }))
  } catch (error: any) {
    alert(error.message)
    tenantCode.value = session.value?.tenant.code ?? ''
  }
}

async function logout() {
  const email = claims.value?.email
  await live.stop()
  setSession(null)
  await navigateTo({ path: '/login', query: email ? { email } : {} })
}

defineExpose({ logout })
</script>

<template>
  <header class="bar">
    <div>
      <strong>Harcamalar</strong>
      <select v-if="session && session.tenants.length > 1" v-model="tenantCode" class="tenant" aria-label="Şirket" @change="switchTenant">
        <option v-for="t in session.tenants" :key="t.id" :value="t.code">{{ label(t) }}</option>
      </select>
    </div>
    <div class="right">
      <span class="dot" :class="{ on: live.connected.value }" title="Canlı bildirim" />
      <span>{{ claims?.email }} ({{ roles.join(', ') }})</span> ·
      <template v-if="roles.includes('Admin')">
        <a class="link" :href="grafanaUrl" target="_blank" rel="noopener">Metrikler</a> ·
      </template>
      <button class="link" type="button" @click="logout">Çıkış</button>
    </div>
  </header>
</template>
