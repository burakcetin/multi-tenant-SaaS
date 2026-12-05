<script setup lang="ts">
const { session, roles, isApprover } = useSession()
const live = useLiveNotifications()
const header = ref<{ logout: () => Promise<void> } | null>(null)

type Tab = 'mine' | 'approvals' | 'all' | 'report' | 'users' | 'rules' | 'notifications'

// Sekmeler role göre: personel kendi talepleri; HR/Admin onay, tüm talepler, rapor; Admin kullanıcılar ve onay kuralları; herkes bildirimler.
const tabs = computed(() => {
  const list: { id: Tab; title: string }[] = []
  if (roles.value.includes('Personnel')) list.push({ id: 'mine', title: 'Taleplerim' })
  if (isApprover.value) {
    list.push({ id: 'approvals', title: 'Onay bekleyenler' })
    list.push({ id: 'all', title: 'Tüm talepler' })
    list.push({ id: 'report', title: 'Rapor' })
  }
  if (roles.value.includes('Admin')) {
    list.push({ id: 'users', title: 'Kullanıcılar' })
    list.push({ id: 'rules', title: 'Onay kuralları' })
  }
  list.push({ id: 'notifications', title: 'Bildirimler' })
  return list
})

const active = ref<Tab>('notifications')
let countsTimer: ReturnType<typeof setInterval> | undefined

// Şirket değişince (yeni token) her şey sıfırdan: sekme, liste, SignalR bağlantısı.
watch(() => session.value?.tenant.id, async tenantId => {
  if (!tenantId) return
  active.value = tabs.value[0]!.id
  await live.start()
  await live.refreshTenantCounts()
}, { immediate: true })

// Bildirimler sekmesi açıkken gelenler görülmüş sayılır.
watch([active, () => live.unseen.value], async ([tab, unseen]) => {
  if (tab === 'notifications' && unseen > 0) await live.markSeen()
})
watch(active, async tab => { if (tab === 'notifications') await live.markSeen() })

onMounted(() => { countsTimer = setInterval(() => live.refreshTenantCounts(), 30_000) })
onBeforeUnmount(() => {
  clearInterval(countsTimer)
  live.stop()
})
</script>

<template>
  <div v-if="session">
    <AppHeader ref="header" />

    <!-- Yeni şirkete eklenme veya rol değişikliği: mevcut token eski, tekrar giriş gerekir. -->
    <div v-if="live.reloginMessage.value" class="card notice">
      <span>{{ live.reloginMessage.value }}</span>
      <div class="actions">
        <button type="button" @click="header?.logout()">Çıkış yap ve tekrar gir</button>
        <button type="button" class="secondary" @click="live.reloginMessage.value = null">Sonra</button>
      </div>
    </div>

    <nav>
      <button v-for="tab in tabs" :key="tab.id" type="button" :class="{ active: active === tab.id }" @click="active = tab.id">
        {{ tab.title }}
        <span v-if="tab.id === 'notifications' && live.unseen.value > 0" class="badge">{{ live.unseen.value }}</span>
      </button>
    </nav>

    <!-- key: şirket değişince bileşenler yeniden oluşur, önceki şirketin verisi ekranda kalmaz. -->
    <MyExpenses v-if="active === 'mine'" :key="`mine-${session.tenant.id}`" />
    <Approvals v-else-if="active === 'approvals'" :key="`approvals-${session.tenant.id}`" />
    <AllExpenses v-else-if="active === 'all'" :key="`all-${session.tenant.id}`" />
    <ApprovalReport v-else-if="active === 'report'" :key="`report-${session.tenant.id}`" />
    <Users v-else-if="active === 'users'" :key="`users-${session.tenant.id}`" />
    <ApprovalRules v-else-if="active === 'rules'" :key="`rules-${session.tenant.id}`" />
    <NotificationList v-else />
  </div>
</template>
