interface RequestOptions {
  method?: 'GET' | 'POST' | 'PUT' | 'DELETE'
  body?: Record<string, unknown> | FormData
  responseType?: 'json' | 'blob'
}

// İki API'ye aktif şirketin token'ıyla istek; ProblemDetails hatası okunur bir mesaja çevrilir.
export function useApi() {
  const config = useRuntimeConfig().public
  const { session, setSession } = useSession()

  async function request<T>(baseURL: string, path: string, options: RequestOptions = {}): Promise<T> {
    try {
      return await $fetch<T>(path, {
        baseURL,
        method: options.method ?? 'GET',
        body: options.body,
        responseType: options.responseType,
        headers: session.value ? { Authorization: `Bearer ${session.value.accessToken}` } : {}
      })
    } catch (error: any) {
      if (error?.response?.status === 401 && session.value) {
        setSession(null)
        await navigateTo('/login')
        throw new Error('Oturum süresi doldu, tekrar giriş yapın.')
      }
      const problem = error?.data
      const message = problem?.errors ? Object.values(problem.errors).flat().join(' ') : problem?.title
      throw new Error(message ?? 'İstek başarısız.')
    }
  }

  return {
    expenses: <T>(path: string, options?: RequestOptions) => request<T>(config.expenseApi, path, options),
    notifications: <T>(path: string, options?: RequestOptions) => request<T>(config.notificationApi, path, options)
  }
}
