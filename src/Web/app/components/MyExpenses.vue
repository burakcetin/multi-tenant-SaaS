<script setup lang="ts">
import type { Expense, PagedResult, ReceiptScan } from '~/types'

const api = useApi()
const live = useLiveNotifications()

const items = ref<Expense[]>([])
const error = ref('')
const loaded = ref(false)

const formOpen = ref(false)
const formError = ref('')
const form = reactive({ category: 'Travel', amount: null as number | null, currency: 'TRY', description: '' })

const receipt = ref<ReceiptScan | null>(null)
const reading = ref(false)

// Fiş seçilince yüklenir, OCR ile okunan toplam tutar alanına önerilir; kullanıcı düzeltebilir.
async function uploadReceipt(event: Event) {
  const file = (event.target as HTMLInputElement).files?.[0]
  receipt.value = null
  formError.value = ''
  if (!file) return

  const body = new FormData()
  body.append('file', file)
  reading.value = true
  try {
    receipt.value = await api.expenses<ReceiptScan>('/api/receipts', { method: 'POST', body })
    if (receipt.value.totalAmount) {
      form.amount = receipt.value.totalAmount
      form.currency = 'TRY'
    }
  } catch (e: any) {
    formError.value = e.message
  } finally {
    reading.value = false
  }
}

const receiptInfo = computed(() => {
  const r = receipt.value
  if (!r) return ''
  if (!r.ocrSucceeded) return 'Fiş kaydedildi, okunamadı (OCR servisi yanıt vermedi). Alanları elle doldurun.'
  const parts = [
    r.receiptDate && `Tarih ${new Date(r.receiptDate).toLocaleDateString('tr-TR')}`,
    r.totalAmount && `Toplam ${formatMoney(r.totalAmount, 'TRY')}`,
    r.serial && `Seri ${r.serial}`,
    r.number && `No ${r.number}`,
    r.taxNo && `VKN ${r.taxNo}`
  ].filter(Boolean)
  return parts.length ? `Fişten okunan: ${parts.join(' · ')}` : 'Fiş kaydedildi, alan okunamadı. Alanları elle doldurun.'
})

async function load() {
  error.value = ''
  try {
    // Personel için API zaten sadece kendi taleplerini döner.
    items.value = (await api.expenses<PagedResult<Expense>>('/api/expenses?pageSize=100')).items
  } catch (e: any) {
    error.value = e.message
  } finally {
    loaded.value = true
  }
}

function closeForm() {
  Object.assign(form, { category: 'Travel', amount: null, currency: 'TRY', description: '' })
  receipt.value = null
  formError.value = ''
  formOpen.value = false
}

async function save() {
  formError.value = ''
  try {
    await api.expenses('/api/expenses', { method: 'POST', body: { ...form, receiptId: receipt.value?.id ?? null } })
    closeForm()
    await load()
  } catch (e: any) {
    formError.value = e.message
  }
}

async function act(expense: Expense, action: 'submit' | 'delete') {
  error.value = ''
  try {
    if (action === 'submit') await api.expenses(`/api/expenses/${expense.id}/submit`, { method: 'POST' })
    else await api.expenses(`/api/expenses/${expense.id}`, { method: 'DELETE' })
    await load()
  } catch (e: any) {
    error.value = e.message
  }
}

onMounted(load)
// Bildirim bir talebin durumunu değiştirmiş olabilir (onay/red).
watch(live.lastReceived, load)
</script>

<template>
  <section class="card">
    <div class="head">
      <h2>Taleplerim</h2>
      <button v-if="!formOpen" type="button" @click="formOpen = true">Yeni talep</button>
    </div>

    <form v-if="formOpen" @submit.prevent="save">
      <label for="receipt">Fiş görseli (opsiyonel, JPG/PNG, en fazla 5 MB)</label>
      <input id="receipt" type="file" accept="image/jpeg,image/png" :disabled="reading" @change="uploadReceipt">
      <p class="hint samples">
        Denemek için örnek fişler:
        <a v-for="n in 4" :key="n" :href="`/samples/fis-${n}.jpg`" :download="`ornek-fis-${n}.jpg`">Fiş {{ n }}</a>
      </p>
      <p v-if="reading" class="meta">Fiş okunuyor…</p>
      <p v-else-if="receipt" class="meta">{{ receiptInfo }}</p>
      <p v-if="receipt?.duplicateExpenseId" class="warn">Bu fiş daha önce başka bir talepte kullanılmış. Yine de eklenebilir; onaycıya uyarı olarak gösterilir.</p>

      <div class="grid">
        <div>
          <label for="category">Kategori</label>
          <select id="category" v-model="form.category">
            <option v-for="(title, value) in CATEGORY_LABELS" :key="value" :value="value">{{ title }}</option>
          </select>
        </div>
        <div>
          <label for="amount">Tutar</label>
          <input id="amount" v-model.number="form.amount" type="number" min="0.01" step="0.01" required>
        </div>
        <div>
          <label for="currency">Para birimi</label>
          <select id="currency" v-model="form.currency"><option>TRY</option><option>USD</option><option>EUR</option></select>
        </div>
      </div>
      <label for="description">Açıklama (en az 20 karakter)</label>
      <textarea id="description" v-model="form.description" minlength="20" required />
      <div class="actions">
        <button type="submit" :disabled="reading">Taslak olarak kaydet</button>
        <button type="button" class="secondary" @click="closeForm">Vazgeç</button>
      </div>
      <div v-if="formError" class="error">{{ formError }}</div>
    </form>

    <div v-if="error" class="error">{{ error }}</div>
    <p v-if="loaded && !items.length" class="empty">Henüz talebiniz yok.</p>

    <ul class="rows">
      <li v-for="e in items" :key="e.id">
        <ExpenseSummary :expense="e" show-status />
        <div v-if="e.status === 'Draft'" class="actions">
          <button @click="act(e, 'submit')">Onaya gönder</button>
          <button class="danger" @click="act(e, 'delete')">Sil</button>
        </div>
        <div v-else-if="e.status === 'Pending'" class="meta">
          Sıradaki onay: {{ e.currentApproverRole }} · Adım {{ e.currentStep + 1 }}/{{ e.approvalSteps.length }}
        </div>
        <div v-else-if="e.status === 'Rejected'" class="meta">Red nedeni: {{ e.rejectionReason }}</div>
      </li>
    </ul>
  </section>
</template>
