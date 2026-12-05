<script setup lang="ts">
import type { Expense, PagedResult } from '~/types'

const api = useApi()
const live = useLiveNotifications()
const { claims, roles } = useSession()

const items = ref<Expense[]>([])
const error = ref('')
const loaded = ref(false)

// Satır bazında durum: red nedeni alanı açık mı, girilen neden, satırdaki hata.
const rejectingId = ref<string | null>(null)
const reason = ref('')
const rowErrors = ref<Record<string, string>>({})

async function load() {
  error.value = ''
  try {
    const page = await api.expenses<PagedResult<Expense>>('/api/expenses?status=Pending&pageSize=100')
    // Sıradaki adımı benim rolümde olanlar; kendi taleplerim hariç.
    items.value = page.items.filter(e =>
      e.currentApproverRole && roles.value.includes(e.currentApproverRole) && e.employeeId !== claims.value?.sub)
  } catch (e: any) {
    error.value = e.message
  } finally {
    loaded.value = true
  }
}

function startReject(id: string) {
  rejectingId.value = id
  reason.value = ''
}

async function decide(expense: Expense, decision: 'approve' | 'reject') {
  rowErrors.value = { ...rowErrors.value, [expense.id]: '' }
  try {
    if (decision === 'approve') await api.expenses(`/api/expenses/${expense.id}/approve`, { method: 'POST' })
    else await api.expenses(`/api/expenses/${expense.id}/reject`, { method: 'POST', body: { reason: reason.value } })
    rejectingId.value = null
    await load()
  } catch (e: any) {
    rowErrors.value = { ...rowErrors.value, [expense.id]: e.message }
  }
}

onMounted(load)
watch(live.lastReceived, load)
</script>

<template>
  <section class="card">
    <h2>Onayınızı bekleyenler</h2>
    <div v-if="error" class="error">{{ error }}</div>
    <p v-if="loaded && !items.length" class="empty">Onayınızı bekleyen talep yok.</p>

    <ul class="rows">
      <li v-for="e in items" :key="e.id">
        <ExpenseSummary :expense="e" />
        <div class="meta">Adım {{ e.currentStep + 1 }}/{{ e.approvalSteps.length }} · {{ e.currentApproverRole }} onayı bekleniyor</div>

        <div v-if="rejectingId !== e.id" class="actions">
          <button @click="decide(e, 'approve')">Onayla</button>
          <button class="danger" @click="startReject(e.id)">Reddet</button>
        </div>
        <!-- Red nedeni alanı sadece "Reddet"e basılınca görünür. -->
        <div v-else class="inline">
          <input v-model="reason" placeholder="Red nedeni (en az 10 karakter)">
          <button class="danger" @click="decide(e, 'reject')">Reddet</button>
          <button class="secondary" @click="rejectingId = null">Vazgeç</button>
        </div>

        <div v-if="rowErrors[e.id]" class="error">{{ rowErrors[e.id] }}</div>
      </li>
    </ul>
  </section>
</template>
