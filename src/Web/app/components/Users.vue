<script setup lang="ts">
import type { User } from '~/types'

const api = useApi()
const { claims } = useSession()

const ROLES = ['Personnel', 'HR', 'Admin']

const items = ref<User[]>([])
const error = ref('')
const rowErrors = ref<Record<string, string>>({})

const formOpen = ref(false)
const formError = ref('')
const form = reactive({ email: '', fullName: '', password: '', roles: ['Personnel'] as string[] })

// Satırda rol düzenleme: sadece "Rolleri düzenle"ye basılan satırda checkbox'lar görünür.
const editingId = ref<string | null>(null)
const editRoles = ref<string[]>([])

async function load() {
  error.value = ''
  try {
    items.value = await api.expenses<User[]>('/api/users')
  } catch (e: any) {
    error.value = e.message
  }
}

function closeForm() {
  Object.assign(form, { email: '', fullName: '', password: '', roles: ['Personnel'] })
  formError.value = ''
  formOpen.value = false
}

async function create() {
  formError.value = ''
  try {
    await api.expenses('/api/users', { method: 'POST', body: { ...form, password: form.password || null } })
    closeForm()
    await load()
  } catch (e: any) {
    formError.value = e.message
  }
}

function startEdit(user: User) {
  editingId.value = user.id
  editRoles.value = [...user.roles]
}

async function saveRoles(user: User) {
  rowErrors.value = { ...rowErrors.value, [user.id]: '' }
  try {
    await api.expenses(`/api/users/${user.id}/roles`, { method: 'PUT', body: { roles: editRoles.value } })
    editingId.value = null
    await load()
  } catch (e: any) {
    rowErrors.value = { ...rowErrors.value, [user.id]: e.message }
  }
}

async function remove(user: User) {
  if (!confirm(`${user.email} silinsin mi?`)) return
  rowErrors.value = { ...rowErrors.value, [user.id]: '' }
  try {
    await api.expenses(`/api/users/${user.id}`, { method: 'DELETE' })
    await load()
  } catch (e: any) {
    rowErrors.value = { ...rowErrors.value, [user.id]: e.message }
  }
}

onMounted(load)
</script>

<template>
  <section class="card">
    <div class="head">
      <h2>Kullanıcılar</h2>
      <button v-if="!formOpen" type="button" @click="formOpen = true">Yeni kullanıcı</button>
    </div>

    <form v-if="formOpen" @submit.prevent="create">
      <div class="grid two">
        <div>
          <label for="u-email">Email</label>
          <input id="u-email" v-model="form.email" type="email" required>
        </div>
        <div>
          <label for="u-name">Ad soyad</label>
          <input id="u-name" v-model="form.fullName" required>
        </div>
      </div>
      <label for="u-password">Şifre</label>
      <input id="u-password" v-model="form.password" type="password" minlength="8" autocomplete="new-password">
      <p class="hint">Kişinin başka bir şirkette hesabı varsa boş bırakın: mevcut şifresiyle girer, kendisine bildirim gider.</p>
      <label>Roller</label>
      <div class="checks">
        <label v-for="r in ROLES" :key="r" class="check"><input v-model="form.roles" type="checkbox" :value="r"> {{ ROLE_LABELS[r] }}</label>
      </div>
      <div class="actions">
        <button type="submit" :disabled="!form.roles.length">Ekle</button>
        <button type="button" class="secondary" @click="closeForm">Vazgeç</button>
      </div>
      <div v-if="formError" class="error">{{ formError }}</div>
    </form>

    <div v-if="error" class="error">{{ error }}</div>

    <ul class="rows">
      <li v-for="u in items" :key="u.id">
        <div class="row-top">
          <div>
            <div>{{ u.fullName }}</div>
            <div class="meta">{{ u.email }}</div>
          </div>
          <div v-if="editingId !== u.id" class="meta">{{ u.roles.map(r => ROLE_LABELS[r] ?? r).join(', ') }}</div>
        </div>

        <div v-if="editingId === u.id" class="inline">
          <label v-for="r in ROLES" :key="r" class="check"><input v-model="editRoles" type="checkbox" :value="r"> {{ ROLE_LABELS[r] }}</label>
          <button type="button" :disabled="!editRoles.length" @click="saveRoles(u)">Kaydet</button>
          <button type="button" class="secondary" @click="editingId = null">Vazgeç</button>
        </div>
        <div v-else class="actions">
          <button type="button" class="secondary" @click="startEdit(u)">Rolleri düzenle</button>
          <button v-if="u.id !== claims?.sub" type="button" class="danger" @click="remove(u)">Sil</button>
        </div>

        <div v-if="rowErrors[u.id]" class="error">{{ rowErrors[u.id] }}</div>
      </li>
    </ul>
  </section>
</template>
