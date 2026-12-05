export default defineNuxtRouteMiddleware(to => {
  const { session } = useSession()
  if (!session.value && to.path !== '/login') return navigateTo('/login')
  if (session.value && to.path === '/login') return navigateTo('/')
})
