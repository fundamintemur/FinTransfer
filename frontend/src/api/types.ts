export type CurrentUser = {
  id: string;
  firstName: string;
  lastName: string;
  email: string;
  role: "Customer" | "BackOffice" | string;
};

export type AccessTokenResponse = {
  accessToken: string;
  accessExpiresAt: string;
  user: CurrentUser;
};

export type Customer = {
  id: string;
  firstName: string;
  lastName: string;
  email: string;
  role: string;
  isActive: boolean;
  createdAt: string;
};

export type Account = {
  id: string;
  customerId: string;
  accountNumber: string;
  name: string;
  balance: string;
  currency: string;
  status: "Active" | "Passive" | string;
  type: string;
  createdAt: string;
};

export type TransactionEntry = {
  id: string;
  accountId: string;
  direction: "Debit" | "Credit" | string;
  amount: string;
  lineNumber: number;
};

export type TransactionDetail = {
  id: string;
  referenceNumber: string;
  type: string;
  status: string;
  amount: string;
  sourceAccountId: string;
  destinationAccountId: string;
  failureCode: string | null;
  createdAt: string;
  entries: TransactionEntry[];
};

export type TransactionItem = {
  id: string;
  referenceNumber: string;
  type: string;
  status: string;
  amount: string;
  sourceAccountId: string;
  destinationAccountId: string;
  failureCode: string | null;
  createdAt: string;
};

export type Paged<T> = {
  items: T[];
  page: number;
  pageSize: number;
  totalCount: number;
  totalPages: number;
};

export type HistoryQuery = {
  from?: string;
  to?: string;
  type?: string;
  status?: string;
  minAmount?: string;
  maxAmount?: string;
  page?: number;
  pageSize?: number;
  sort?: "createdAt" | "amount";
  direction?: "asc" | "desc";
  accountId?: string;
};

export type ReportSummary = {
  totalInflow: string;
  totalOutflow: string;
  netFlow: string;
  succeededCount: number;
  succeededTotal: string;
  failedCount: number;
  failedTotal: string;
};

export type PeriodBucket = {
  periodStart: string;
  totalInflow: string;
  totalOutflow: string;
  succeededCount: number;
  failedCount: number;
};

export type AccountMovement = {
  accountId: string;
  accountNumber: string;
  name: string;
  totalInflow: string;
  totalOutflow: string;
  netFlow: string;
  succeededCount: number;
  failedCount: number;
};

export type ProblemDetails = {
  type?: string;
  title?: string;
  status?: number;
  detail?: string;
  code?: string;
  errors?: Record<string, string[]>;
  traceId?: string;
};
