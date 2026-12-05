export interface TenantInfo { id: string; code: string; name: string }

export interface Session {
  accessToken: string
  expiresAt: string
  tenant: TenantInfo
  tenants: TenantInfo[]
}

export type ExpenseStatus = 'Draft' | 'Pending' | 'Approved' | 'Rejected'

export interface Expense {
  id: string
  employeeId: string
  category: string
  amount: number
  currency: string
  exchangeRate: number | null
  amountInTry: number | null
  description: string
  status: ExpenseStatus
  approvalSteps: string[]
  currentStep: number
  currentApproverRole: string | null
  rejectionReason: string | null
  receiptId: string | null
  duplicateReceiptExpenseId: string | null
  employeeName: string | null
  createdAt: string
}

// POST /api/receipts yanıtı: OCR ile okunan alanlar (okunamayan null).
export interface ReceiptScan {
  id: string
  fileName: string
  ocrSucceeded: boolean
  receiptDate: string | null
  totalAmount: number | null
  serial: string | null
  number: string | null
  taxNo: string | null
  duplicateExpenseId: string | null
}

export interface User { id: string; email: string; fullName: string; roles: string[] }

export interface ApprovalRule { id: string; thresholdTry: number; steps: string[] }

export interface UserTotal { userId: string; name: string; count: number; totalTry: number }

export interface ApprovalReport {
  year: number
  month: number
  myCount: number
  myTotalTry: number
  byApprover: UserTotal[]
  byEmployee: UserTotal[]
}

export interface PagedResult<T> { items: T[]; page: number; pageSize: number; totalCount: number }

export interface AppNotification {
  id: string
  expenseId: string | null
  type: string
  message: string
  createdAt: string
  isNew?: boolean
}
