<script setup lang="ts">
const live = useLiveNotifications()
</script>

<template>
  <section class="card">
    <h2>Bildirimler</h2>
    <p v-if="!live.items.value.length" class="empty">Henüz bildirim yok.</p>
    <ul class="rows">
      <li v-for="n in live.items.value" :key="n.id" :class="{ new: n.isNew }">
        <div class="meta">{{ formatDate(n.createdAt) }}</div>
        {{ n.message }}
      </li>
    </ul>
  </section>
</template>
