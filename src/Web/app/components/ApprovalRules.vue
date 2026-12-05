<script setup lang="ts">
import type { ApprovalRule } from '~/types'

const api = useApi()

// Personel onay adımı olamaz (API de reddeder).
const STEP_ROLES = ['HR', 'Admin']

const items = ref<ApprovalRule[]>([])
const error = ref('')
const rowErrors = ref<Record<string, string>>({})

// Tek form: editingId boşsa yeni kural, doluysa o kuralın düzenlenmesi.
const formOpen = ref(false)
const editingId = ref<string | null>(null)
const formError = ref('')
const form = reactive({ thresholdTry: null as number | null, steps: ['HR'] as string[] })

// 0 TL'lik temel kuralın eşiği değiştirilemez, sadece adımları.
const editingBase = computed(() => items.value.some(r => r.id === editingId.value && r.thresholdTry === 0))

const describe = (rule: ApprovalRule) =>
  rule.thresholdTry === 0 ? 'Tüm talepler (temel kural)' : `${formatMoney(rule.thresholdTry, 'TL')} üzeri`

async function load() {
  error.value = ''
  try {
    const rules = await api.expenses<ApprovalRule[]>('/api/approval-rules')
    items.value = rules.sort((a, b) => a.thresholdTry - b.thresholdTry)
  } catch (e: any) {
    error.value = e.message
  }
}

function openNew() {
  editingId.value = null
  Object.assign(form, { thresholdTry: null, steps: ['HR'] })
  formError.value = ''
  formOpen.value = true
}

function startEdit(rule: ApprovalRule) {
  editingId.value = rule.id
  Object.assign(form, { thresholdTry: rule.thresholdTry, steps: [...rule.steps] })
  formError.value = ''
  formOpen.value = true
}

async function save() {
  formError.value = ''
  try {
    const body = { thresholdTry: form.thresholdTry, steps: form.steps }
    if (editingId.value) await api.expenses(`/api/approval-rules/${editingId.value}`, { method: 'PUT', body })
    else await api.expenses('/api/approval-rules', { method: 'POST', body })
    formOpen.value = false
    await load()
  } catch (e: any) {
    formError.value = e.message
  }
}

async function remove(rule: ApprovalRule) {
  if (!confirm(`${describe(rule)} kuralı silinsin mi?`)) return
  rowErrors.value = { ...rowErrors.value, [rule.id]: '' }
  try {
    await api.expenses(`/api/approval-rules/${rule.id}`, { method: 'DELETE' })
    await load()
  } catch (e: any) {
    rowErrors.value = { ...rowErrors.value, [rule.id]: e.message }
  }
}

onMounted(load)
</script>

<template>
  <section class="card">
    <div class="head">
      <h2>Onay kuralları</h2>
      <button v-if="!formOpen" type="button" @click="openNew">Yeni kural</button>
    </div>
    <p class="hint">Talebin TL karşılığı bir eşiği aşarsa o kuralın adımları sırayla onaylar; birden fazla eşik aşılırsa en yükseği geçerlidir. Değişiklik onaydaki talepleri etkilemez.</p>

    <form v-if="formOpen" @submit.prevent="save">
      <label for="r-threshold">Eşik (TL)</label>
      <input id="r-threshold" v-model.number="form.thresholdTry" type="number" min="0" step="0.01" required :disabled="editingBase">
      <p v-if="editingBase" class="hint">Temel kuralın eşiği değiştirilemez; sadece adımları düzenlenir.</p>

      <label>Onay adımları (sırayla)</label>
      <div v-for="(_, i) in form.steps" :key="i" class="inline">
        <span class="meta">{{ i + 1 }}.</span>
        <select v-model="form.steps[i]" :aria-label="`${i + 1}. adım`">
          <option v-for="r in STEP_ROLES" :key="r" :value="r">{{ ROLE_LABELS[r] }}</option>
        </select>
        <button v-if="form.steps.length > 1" type="button" class="secondary" @click="form.steps.splice(i, 1)">Kaldır</button>
      </div>
      <button type="button" class="link" @click="form.steps.push('Admin')">+ Adım ekle</button>

      <div class="actions">
        <button type="submit">{{ editingId ? 'Kaydet' : 'Ekle' }}</button>
        <button type="button" class="secondary" @click="formOpen = false">Vazgeç</button>
      </div>
      <div v-if="formError" class="error">{{ formError }}</div>
    </form>

    <div v-if="error" class="error">{{ error }}</div>

    <ul class="rows">
      <li v-for="r in items" :key="r.id">
        <div class="row-top">
          <div>{{ describe(r) }}</div>
          <div class="meta">{{ r.steps.map(s => ROLE_LABELS[s] ?? s).join(' → ') }}</div>
        </div>
        <div class="actions">
          <button type="button" class="secondary" @click="startEdit(r)">Düzenle</button>
          <button v-if="r.thresholdTry !== 0" type="button" class="danger" @click="remove(r)">Sil</button>
        </div>
        <div v-if="rowErrors[r.id]" class="error">{{ rowErrors[r.id] }}</div>
      </li>
    </ul>
  </section>
</template>
