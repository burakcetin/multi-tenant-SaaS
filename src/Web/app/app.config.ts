// Hızlı test için seed kullanıcıları (DbSeeder ile aynı). Production'da boş bırakılır; login'deki liste görünmez.
export default defineAppConfig({
  demoPassword: 'Passw0rd!',
  demoUsers: [
    { email: 'admin@acme.test', label: 'Acme · Admin' },
    { email: 'hr@acme.test', label: 'Acme · HR' },
    { email: 'yonetici@acme.test', label: 'Acme · HR + Admin' },
    { email: 'personel@acme.test', label: 'Acme · Personel' },
    { email: 'admin@globex.test', label: 'Globex · Admin' },
    { email: 'hr@globex.test', label: 'Globex · HR' },
    { email: 'yonetici@globex.test', label: 'Globex · HR + Admin' },
    { email: 'personel@globex.test', label: 'Globex · Personel' },
    { email: 'personel2@test.com', label: 'Acme · Personel, Globex · HR (şirket değiştirme)' }
  ]
})
