<script setup lang="ts">
import type { Session } from '~/types'

const { demoUsers, demoPassword } = useAppConfig()
const { setSession } = useSession()
const api = useApi()

const demoUser = ref('')
// "Çıkış yapıp tekrar girin" bildiriminden gelindiyse email dolu gelir.
const email = ref(typeof useRoute().query.email === 'string' ? useRoute().query.email as string : '')
const password = ref('')
const error = ref('')
const busy = ref(false)

// Hızlı test: listeden seçince email ve şifre dolar.
watch(demoUser, value => {
  email.value = value
  password.value = value ? demoPassword : ''
})

async function login() {
  unlockAudio()
  error.value = ''
  busy.value = true
  try {
    const session = await api.expenses<Session>('/api/auth/login', {
      method: 'POST',
      body: { email: email.value, password: password.value }
    })
    setSession(session)
    await navigateTo('/')
  } catch {
    error.value = 'Email veya şifre hatalı.'
  } finally {
    busy.value = false
  }
}
</script>

<template>
  <form class="card" @submit.prevent="login">
    <h1>Harcama Yönetimi</h1>

    <div v-if="demoUsers.length">
      <label for="demo-user">Test kullanıcısı</label>
      <select id="demo-user" v-model="demoUser">
        <option value="">Seçin…</option>
        <option v-for="u in demoUsers" :key="u.email" :value="u.email">{{ u.email }} — {{ u.label }}</option>
      </select>
      <p class="hint">Hızlı test için seed kullanıcıları listelendi; seçince email ve şifre otomatik doldurulur.</p>
    </div>

    <label for="email">Email</label>
    <input id="email" v-model="email" type="email" autocomplete="username" required>
    <label for="password">Şifre</label>
    <input id="password" v-model="password" type="password" autocomplete="current-password" required>

    <div class="actions"><button type="submit" :disabled="busy">Giriş</button></div>
    <div v-if="error" class="error">{{ error }}</div>
  </form>
</template>
