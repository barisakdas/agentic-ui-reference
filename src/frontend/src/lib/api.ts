export class ApiError extends Error {
  readonly status: number
  constructor(status: number, message: string) {
    super(message)
    this.status = status
  }
}

async function request<T>(path: string, init?: RequestInit): Promise<T> {
  let response: Response
  try {
    response = await fetch(path, init)
  } catch (error) {
    if (error instanceof DOMException && error.name === 'TimeoutError')
      throw new ApiError(0, 'Sunucu zamanında yanıt vermedi.')
    throw new ApiError(0, 'Sunucuya ulaşılamıyor.')
  }
  if (!response.ok) {
    const problem = (await response.json().catch(() => null)) as { detail?: string } | null
    throw new ApiError(response.status, problem?.detail ?? defaultMessage(response.status))
  }
  return (await response.json()) as T
}

function defaultMessage(status: number) {
  if (status === 404) return 'Kayıt bulunamadı.'
  if (status >= 500) return 'Sunucuda bir hata oluştu.'
  return 'İstek geçersiz.'
}

function send<T>(method: 'POST' | 'PUT', path: string, body: unknown, timeoutMs = 30_000) {
  return request<T>(path, {
    method,
    headers: { 'Content-Type': 'application/json' },
    body: JSON.stringify(body),
    signal: AbortSignal.timeout(timeoutMs),
  })
}

export const api = {
  get: <T>(path: string) => request<T>(path),
  post: <T>(path: string, body: unknown, timeoutMs?: number) => send<T>('POST', path, body, timeoutMs),
  put: <T>(path: string, body: unknown) => send<T>('PUT', path, body),
}

export interface Page<T> {
  items: T[]
  totalCount: number
  page: number
  pageSize: number
}
