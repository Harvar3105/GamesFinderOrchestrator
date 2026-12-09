import { HttpsProxyAgent } from "https-proxy-agent";
import logger from "./logger.js";
import { config } from "./config.js";
import { JSDOM } from 'jsdom';
import fetch, { AbortError, FetchError, Response } from 'node-fetch';

// Errors carry only a description: response bodies (whole HTML pages) are not kept, because failed ids are held
// until the end of the task.
export class HttpStatusError extends Error {
  status: number;
  constructor(status: number, message: string) {
    super(message);
    this.name = 'HttpStatusError';
    this.status = status;
  }
}

export class WrongDataError extends Error {
  constructor(message: string){
    super(message);
    this.name = 'WrongDataError';
  }
}

export type FetchParams = {
  url: string;
  proxy?: string;
  method?: string;
  timeoutMS?: number;
};

export const FetchFailureStatus = {
  Timeout: 504,
  NetworkError: 503,
} as const;

const retryableStatuses = new Set([408, 429]);

export function isRetryableStatus(status: number): boolean {
  return retryableStatuses.has(status) || status >= 500;
}

const timeoutSystemErrorCodes = new Set(['ETIMEDOUT', 'ESOCKETTIMEDOUT', 'UND_ERR_CONNECT_TIMEOUT']);

function buildRequestOptions(timeoutMS: number, method: string = 'GET', proxy?: string) {
  return {
    method,
    redirect: 'follow' as const,
    signal: AbortSignal.timeout(timeoutMS),
    ...(proxy && { agent: new HttpsProxyAgent(proxy) }),
  };
}

// The body of an error response is not needed: it is drained without being buffered, so the connection is released.
function discardBody(res: Response) {
  res.body?.on('error', () => undefined).resume();
}

function toHttpStatusError(err: unknown, url: string, timeoutMS: number): HttpStatusError {
  if (err instanceof HttpStatusError) return err;

  const isTimeout =
    err instanceof AbortError ||
    (err instanceof FetchError && timeoutSystemErrorCodes.has(err.code ?? ''));
  if (isTimeout) {
    return new HttpStatusError(FetchFailureStatus.Timeout, `Request to ${url} timed out after ${timeoutMS}ms`);
  }

  const reason = err instanceof Error ? err.message : String(err);
  return new HttpStatusError(FetchFailureStatus.NetworkError, `Request to ${url} failed: ${reason}`);
}

export async function fetchJson(params: FetchParams): Promise<any> {
  const timeoutMS = params.timeoutMS ?? config.backendTimeoutMs;
  let body: string;
  try {
    const res = await fetch(params.url, buildRequestOptions(timeoutMS, params.method, params.proxy));

    if (!res.ok) {
      discardBody(res);
      throw new HttpStatusError(res.status, `HTTP ${res.status} ${res.statusText}`);
    }
    body = await res.text();
  } catch (err) {
    const error = toHttpStatusError(err, params.url, timeoutMS);
    logger.error(`❌Error fetching JSON from ${params.url}: ${error.status} ${error.message}`);
    throw error;
  }

  try {
    return JSON.parse(body);
  } catch (parseErr) {
    logger.error(`❌Error parsing JSON from ${params.url}: ${parseErr instanceof Error ? parseErr.message : parseErr}`);
    throw new WrongDataError(`Invalid JSON received from ${params.url}`);
  }
}

export async function fetchHTML(url: string, proxy?: string, timeoutMS: number = 10000): Promise<string> {
  let html: string;
  try {
    const res = await fetch(url, buildRequestOptions(timeoutMS, 'GET', proxy));

    if (!res.ok) {
      discardBody(res);
      throw new HttpStatusError(res.status, `Could not fetch HTML from ${url}: HTTP ${res.status} ${res.statusText}`);
    }
    html = await res.text();
  } catch (err) {
    const error = toHttpStatusError(err, url, timeoutMS);
    logger.error(`❌Error fetching HTML from ${url}: ${error.status} ${error.message}`);
    throw error;
  }

  if (html.trim().length === 0) throw new WrongDataError("Recieved html is blank!");
  return html;
}

// The scrapers read neither styles nor scripts; removing them keeps jsdom from building a CSSOM and script nodes.
const STYLE_AND_SCRIPT_ELEMENTS = /<(style|script)\b[^>]*>[\s\S]*?<\/\1\s*>/gi;

// Parses the page once, lets `read` take plain values out of the document and closes the jsdom window afterwards,
// so the DOM does not outlive the call. `read` must not return DOM nodes.
export function readHtmlDocument<T>(html: string, read: (document: Document) => T): T {
  const dom = new JSDOM(html.replace(STYLE_AND_SCRIPT_ELEMENTS, ''), { contentType: 'text/html' });
  try {
    return read(dom.window.document);
  } finally {
    dom.window.close();
  }
}
