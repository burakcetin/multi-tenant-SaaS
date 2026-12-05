// SPA: case backend odaklı, SSR'a gerek yok. `nuxt generate` statik dosya üretir, nginx servis eder.
export default defineNuxtConfig({
  compatibilityDate: '2025-07-15',
  ssr: false,
  devtools: { enabled: false },
  devServer: { port: 5000 },
  css: ['~/assets/main.css'],
  app: {
    head: { title: 'Harcamalar', htmlAttrs: { lang: 'tr' } }
  },
  // Tarayıcının eriştiği adresler; NUXT_PUBLIC_EXPENSE_API / NUXT_PUBLIC_NOTIFICATION_API / NUXT_PUBLIC_GRAFANA ile değiştirilebilir.
  runtimeConfig: {
    public: {
      expenseApi: 'http://localhost:5001',
      notificationApi: 'http://localhost:5002',
      // Admin'in başlıktaki "Metrikler" bağlantısı: Grafana dashboard'ları.
      grafana: 'http://localhost:3000/d/expense-performance'
    }
  }
})
