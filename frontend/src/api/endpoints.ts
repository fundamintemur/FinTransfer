import { api } from "./client.ts";
import type {
  AccessTokenResponse,
  Account,
  AccountMovement,
  CurrentUser,
  Customer,
  HistoryQuery,
  Paged,
  PeriodBucket,
  ReportSummary,
  TransactionDetail,
  TransactionItem,
} from "./types.ts";

const requestHeader = { "X-FinTransfer-Request": "1" };

export async function login(email: string, password: string) {
  const response = await api.post<AccessTokenResponse>("/api/auth/login", { email, password });
  return response.data;
}

export async function register(firstName: string, lastName: string, email: string, password: string) {
  const response = await api.post<AccessTokenResponse>("/api/auth/register", {
    firstName,
    lastName,
    email,
    password,
  });
  return response.data;
}

export async function logout() {
  await api.post("/api/auth/logout", null, { headers: requestHeader });
}

export async function getMe() {
  const response = await api.get<CurrentUser>("/api/auth/me");
  return response.data;
}

export async function listCustomers() {
  const response = await api.get<Customer[]>("/api/customers");
  return response.data;
}

export async function createCustomer(body: { firstName: string; lastName: string; email: string; password: string }) {
  const response = await api.post<Customer>("/api/customers", body);
  return response.data;
}

export async function updateCustomer(
  id: string,
  body: { firstName: string; lastName: string; isActive?: boolean | null },
) {
  const response = await api.put<Customer>(`/api/customers/${id}`, body);
  return response.data;
}

export async function listCustomerAccounts(customerId: string) {
  const response = await api.get<Account[]>(`/api/customers/${customerId}/accounts`);
  return response.data;
}

export async function listAccounts() {
  const response = await api.get<Account[]>("/api/accounts");
  return response.data;
}

export async function getAccount(id: string) {
  const response = await api.get<Account>(`/api/accounts/${id}`);
  return response.data;
}

export async function createAccount(name: string, customerId?: string) {
  const response = await api.post<Account>("/api/accounts", {
    name,
    customerId: customerId ?? null,
  });
  return response.data;
}

export async function changeAccountStatus(id: string, status: "Active" | "Passive") {
  const response = await api.patch<Account>(`/api/accounts/${id}/status`, { status });
  return response.data;
}

export async function listTransactions(query: HistoryQuery) {
  const { accountId, ...params } = query;
  const path = accountId ? `/api/accounts/${accountId}/transactions` : "/api/transactions";
  const response = await api.get<Paged<TransactionItem>>(path, { params });
  return response.data;
}

export async function getTransaction(id: string) {
  const response = await api.get<TransactionDetail>(`/api/transactions/${id}`);
  return response.data;
}

function moneyHeaders(idempotencyKey: string) {
  return { "Idempotency-Key": idempotencyKey };
}

export async function deposit(accountId: string, amount: string, idempotencyKey: string) {
  const response = await api.post<TransactionDetail>(
    "/api/transactions/deposit",
    { accountId, amount },
    { headers: moneyHeaders(idempotencyKey) },
  );
  return response.data;
}

export async function withdraw(accountId: string, amount: string, idempotencyKey: string) {
  const response = await api.post<TransactionDetail>(
    "/api/transactions/withdraw",
    { accountId, amount },
    { headers: moneyHeaders(idempotencyKey) },
  );
  return response.data;
}

export async function transfer(sourceAccountId: string, destinationAccountNumber: string, amount: string, idempotencyKey: string) {
  const response = await api.post<TransactionDetail>(
    "/api/transactions/transfer",
    { sourceAccountId, destinationAccountNumber, amount },
    { headers: moneyHeaders(idempotencyKey) },
  );
  return response.data;
}

export async function reportSummary(accountId?: string, from?: string, to?: string) {
  const response = await api.get<ReportSummary>("/api/reports/summary", {
    params: { accountId, from, to },
  });
  return response.data;
}

export async function reportPeriods(granularity: "day" | "week" | "month", accountId?: string, from?: string, to?: string) {
  const response = await api.get<PeriodBucket[]>("/api/reports/periods", {
    params: { granularity, accountId, from, to },
  });
  return response.data;
}

export async function reportAccounts(accountId?: string, from?: string, to?: string) {
  const response = await api.get<AccountMovement[]>("/api/reports/accounts", {
    params: { accountId, from, to },
  });
  return response.data;
}
