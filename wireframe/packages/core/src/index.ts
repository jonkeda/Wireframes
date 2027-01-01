// Wireframe Core Library
// Main entry point

export * from './lexer/index.js';
export * from './parser/index.js';
export * from './renderer/index.js';
export * from './cache.js';
export * from './performance.js';
export * from './accessibility.js';
export * from './strict.js';

import { Lexer } from './lexer/index.js';
import { Parser, parse } from './parser/index.js';
import { render, SVGRenderer, getTheme } from './renderer/index.js';
import type { Theme } from './renderer/index.js';
import {
  renderCache,
  generateCacheKey,
  getAllCacheStats,
  clearAllCaches,
} from './cache.js';
import {
  perfCollector,
  benchmark,
  formatBenchmarkResult,
  createTimer,
  debounce,
  throttle,
} from './performance.js';
import {
  checkContrast,
  auditTheme,
  getAriaRole,
  getAriaAttributes,
} from './accessibility.js';

/**
 * Compile options
 */
export interface CompileOptions {
  width?: number;
  height?: number;
  /** A theme object, or the name of a registered or built-in theme */
  theme?: string | Theme;
  /** Use cache for repeated compilations (default: true) */
  useCache?: boolean;
}

/**
 * Compile result
 */
export interface CompileResult {
  svg: string;
  errors: Array<{ message: string; line: number; column: number }>;
  /** Whether the result was from cache */
  cached?: boolean;
  /** Time taken in milliseconds */
  duration?: number;
}

/**
 * Compile Wireframe source to SVG
 */
export function compile(
  source: string,
  options: CompileOptions = {}
): CompileResult {
  const timer = createTimer();
  const useCache = options.useCache !== false;

  // Check render cache first
  // A theme object is not a stable cache key: compile it without the cache
  const cacheable = useCache && typeof options.theme !== 'object';
  if (cacheable) {
    const cacheKey = generateCacheKey(source, options as Record<string, unknown>);
    const cached = renderCache.get(cacheKey);
    if (cached) {
      return {
        svg: cached,
        errors: [],
        cached: true,
        duration: timer.stop(),
      };
    }
  }

  const { document, errors } = parse(source);

  if (!document) {
    return {
      svg: '',
      errors: errors.map((e) => ({
        message: e.message,
        line: e.location.line,
        column: e.location.column,
      })),
      cached: false,
      duration: timer.stop(),
    };
  }

  const svg = render(document, {
    // No defaults: without a width or a height the picture fits its content
    ...(options.width ? { width: options.width } : {}),
    ...(options.height ? { height: options.height } : {}),
    theme: options.theme || document.style,
  });

  // Store in cache. Only a result without errors is cached: a cache hit returns no errors,
  // so caching a result with errors would make a second compile of the same source look clean
  if (cacheable && errors.length === 0) {
    const cacheKey = generateCacheKey(source, options as Record<string, unknown>);
    renderCache.set(cacheKey, svg, svg.length);
  }

  return {
    svg,
    errors: errors.map((e) => ({
      message: e.message,
      line: e.location.line,
      column: e.location.column,
    })),
    cached: false,
    duration: timer.stop(),
  };
}

/**
 * Compile with caching disabled (for benchmarking)
 */
export function compileNoCache(
  source: string,
  options: Omit<CompileOptions, 'useCache'> = {}
): CompileResult {
  return compile(source, { ...options, useCache: false });
}

/**
 * Create a Wireframe compiler instance
 */
export function createCompiler() {
  return {
    parse,
    render,
    compile,
    compileNoCache,
    Lexer,
    Parser,
    SVGRenderer,
    getTheme,
    // Cache utilities
    getCacheStats: getAllCacheStats,
    clearCache: clearAllCaches,
    // Performance utilities
    benchmark,
    formatBenchmarkResult,
    perfCollector,
  };
}

/**
 * Validate Wireframe source without rendering
 */
export function validate(source: string): {
  valid: boolean;
  errors: Array<{ message: string; line: number; column: number }>;
} {
  const { document, errors } = parse(source);
  return {
    valid: !!document && errors.length === 0,
    errors: errors.map((e) => ({
      message: e.message,
      line: e.location.line,
      column: e.location.column,
    })),
  };
}

// Default export
export default {
  compile,
  compileNoCache,
  validate,
  parse,
  render,
  createCompiler,
  Lexer,
  Parser,
  SVGRenderer,
  getTheme,
  // Cache utilities
  getCacheStats: getAllCacheStats,
  clearCache: clearAllCaches,
  // Performance utilities
  benchmark,
  formatBenchmarkResult,
  debounce,
  throttle,
  createTimer,
  perfCollector,
  // Accessibility utilities
  checkContrast,
  auditTheme,
  getAriaRole,
  getAriaAttributes,
};
