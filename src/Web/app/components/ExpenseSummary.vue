<script setup lang="ts">
import type { Expense } from '~/types'

const props = defineProps<{ expense: Expense; showStatus?: boolean; showEmployee?: boolean }>()
const api = useApi()

// Fiş görseli token gerektirdiği için blob olarak alınıp satırın altında gösterilir.
const receiptUrl = ref<string | null>(null)
const receiptError = ref('')

async function toggleReceipt() {
  if (receiptUrl.value) {
    URL.revokeObjectURL(receiptUrl.value)
    receiptUrl.value = null
    return
  }
  receiptError.value = ''
  try {
    const blob = await api.expenses<Blob>(`/api/expenses/${props.expense.id}/receipt`, { responseType: 'blob' })
    receiptUrl.value = URL.createObjectURL(blob)
  } catch (e: any) {
    receiptError.value = e.message
  }
}

onBeforeUnmount(() => { if (receiptUrl.value) URL.revokeObjectURL(receiptUrl.value) })
</script>

<template>
  <div class="row-top">
    <div>
      <div>{{ expense.description }}</div>
      <div class="meta">
        <template v-if="showEmployee && expense.employeeName">{{ expense.employeeName }} · </template>
        {{ CATEGORY_LABELS[expense.category] ?? expense.category }} · {{ formatDate(expense.createdAt) }}
        <template v-if="showStatus"> · <span class="status" :class="expense.status">{{ STATUS_LABELS[expense.status] }}</span></template>
      </div>
    </div>
    <div class="amount">
      {{ formatMoney(expense.amount, expense.currency) }}
      <div v-if="expense.currency !== 'TRY' && expense.amountInTry" class="meta">≈ {{ formatMoney(expense.amountInTry, 'TRY') }}</div>
    </div>
  </div>
  <div v-if="expense.receiptId" class="meta">
    <button type="button" class="link" @click="toggleReceipt">{{ receiptUrl ? 'Fişi gizle' : 'Fişi gör' }}</button>
    <span v-if="expense.duplicateReceiptExpenseId" class="warn"> · Bu fiş başka bir talepte de kullanılmış</span>
  </div>
  <img v-if="receiptUrl" :src="receiptUrl" alt="Fiş" class="receipt">
  <div v-if="receiptError" class="error">{{ receiptError }}</div>
</template>
