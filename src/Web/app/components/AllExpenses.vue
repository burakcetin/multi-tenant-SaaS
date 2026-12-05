<script setup lang="ts">
import type { Expense, PagedResult } from '~/types'

const api = useApi()
const live = useLiveNotifications()

const items = ref<Expense[]>([])
const error = ref('')
const loaded = ref(false)
const status = ref('')
const approvedByMe = ref(false)

// HR/Admin şirketteki tüm talepleri görür; "Onayladıklarım" herhangi bir adımda benim onayladıklarım.
async function load() {
  error.value = ''
  const query = new URLSearchParams({ pageSize: '100' })
  if (status.value) query.set('status', status.value)
  if (approvedByMe.value) query.set('approvedByMe', 'true')
  try {
    items.value = (await api.expenses<PagedResult<Expense>>(`/api/expenses?${query}`)).items
  } catch (e: any) {
    error.value = e.message
  } finally {
    loaded.value = true
  }
}

onMounted(load)
watch([status, approvedByMe], load)
watch(live.lastReceived, load)
</script>

<template>
  <section class="card">
    <div class="head">
      <h2>Tüm talepler</h2>
      <div class="filters">
        <label class="check"><input v-model="approvedByMe" type="checkbox"> Onayladıklarım</label>
        <select v-model="status" aria-label="Durum">
          <option value="">Tüm durumlar</option>
          <option v-for="(title, value) in STATUS_LABELS" :key="value" :value="value">{{ title }}</option>
        </select>
      </div>
    </div>

    <div v-if="error" class="error">{{ error }}</div>
    <p v-if="loaded && !items.length" class="empty">Talep yok.</p>

    <ul class="rows">
      <li v-for="e in items" :key="e.id">
        <ExpenseSummary :expense="e" show-status show-employee />
        <div v-if="e.status === 'Pending'" class="meta">
          Sıradaki onay: {{ e.currentApproverRole }} · Adım {{ e.currentStep + 1 }}/{{ e.approvalSteps.length }}
        </div>
        <div v-else-if="e.status === 'Rejected'" class="meta">Red nedeni: {{ e.rejectionReason }}</div>
      </li>
    </ul>
  </section>
</template>
