export interface LoginResponse {
  accessToken: string
  tokenType: string
  expiresInSeconds: number
  role: string
  displayName: string
}