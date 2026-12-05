<script setup lang="ts">
import type { ApprovalReport } from '~/types'

const api = useApi()

const now = new Date()
const month = ref(`${now.getFullYear()}-${String(now.getMonth() + 1).padStart(2, '0')}`)
const report = ref<ApprovalReport | null>(null)
const error = ref('')

async function load() {
  error.value = ''
  const [year, m] = month.value.split('-')
  try {
    report.value = await api.expenses<ApprovalReport>(`/api/reports/approvals?year=${year}&month=${Number(m)}`)
  } catch (e: any) {
    error.value = e.message
  }
}

onMounted(load)
watch(month, () => { if (month.value) load() })
</script>

<template>
  <section class="card">
    <div class="head">
      <h2>Onay raporu</h2>
      <input v-model="month" type="month" class="month" aria-label="Ay">
    </div>
    <div v-if="error" class="error">{{ error }}</div>

    <template v-if="report">
      <p class="total">
        Bu ay onayladığınız: <strong>{{ report.myCount }} talep · {{ formatMoney(report.myTotalTry, 'TRY') }}</strong>
      </p>

      <h3>Onaylayan bazında</h3>
      <p v-if="!report.byApprover.length" class="empty">Bu ay onay yok.</p>
      <table v-else>
        <thead><tr><th>Onaylayan</th><th>Onay</th><th>Tutar</th></tr></thead>
        <tbody>
          <tr v-for="t in report.byApprover" :key="t.userId">
            <td>{{ t.name }}</td><td>{{ t.count }}</td><td>{{ formatMoney(t.totalTry, 'TRY') }}</td>
          </tr>
        </tbody>
      </table>

      <h3>Personel bazında (onaylanan talepler)</h3>
      <p v-if="!report.byEmployee.length" class="empty">Bu ay onaylanan talep yok.</p>
      <table v-else>
        <thead><tr><th>Personel</th><th>Talep</th><th>Tutar</th></tr></thead>
        <tbody>
          <tr v-for="t in report.byEmployee" :key="t.userId">
            <td>{{ t.name }}</td><td>{{ t.count }}</td><td>{{ formatMoney(t.totalTry, 'TRY') }}</td>
          </tr>
        </tbody>
      </table>
      <p class="hint">Tutarlar TRY karşılığıdır. İki adımlı bir talep her iki onaylayanın toplamına da girer.</p>
    </template>
  </section>
</template>
