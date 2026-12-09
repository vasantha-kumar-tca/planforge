// Pure decisions for the Bash PreToolUse hook that asks before destructive git branch deletions:
// force-deleting a local branch and deleting a remote branch. Plain `git branch -d` passes untouched.
import { programOf, splitSegments } from './shell-command-guard.mjs';

export const forceDeleteReason = "force-delete needs the user's OK";
export const remoteDeleteReason = "remote branch deletion needs the user's OK";

// Global options of `git` that take a separate argument.
const gitOptionsWithArgument = new Set(['-C', '-c', '--git-dir', '--work-tree', '--namespace']);

const unquote = (token) => token.replace(/^['"]+|['"]+$/g, '');

/** Subcommand and its arguments when the segment runs git, else null. */
function gitInvocation(segment) {
  if (programOf(segment) !== 'git') return null;
  const tokens = segment.trim().split(/\s+/).filter(Boolean).map(unquote);
  const start = tokens.findIndex((token) => /(^|[\\/])git(\.exe)?$/i.test(token));
  const rest = tokens.slice(start + 1);
  for (let i = 0; i < rest.length; i++) {
    if (gitOptionsWithArgument.has(rest[i])) i++;
    else if (!rest[i].startsWith('-')) return { subcommand: rest[i], args: rest.slice(i + 1) };
  }
  return null;
}

const isShortCluster = (token) => /^-[A-Za-z]+$/.test(token);
// git accepts unambiguous abbreviations of long options.
const isLong = (token, option, minLength) => token.length >= minLength && option.startsWith(token.split('=')[0]);

const isDeleteFlag = (token) =>
  (isShortCluster(token) && /[dD]/.test(token)) || isLong(token, '--delete', '--del'.length);
const isForceFlag = (token) =>
  (isShortCluster(token) && /[fD]/.test(token)) || isLong(token, '--force', '--fo'.length);

const isForceDelete = (args) => args.some(isDeleteFlag) && args.some(isForceFlag);

const isRemoteDelete = (args) =>
  args.some((token) => (isShortCluster(token) && token.includes('d')) || isLong(token, '--delete', '--del'.length) || /^\+?:\S/.test(token));

/** Returns the reason to ask the user before running the command, or null when it needs no extra prompt. */
export function checkGitDeletion(command) {
  for (const segment of splitSegments(command ?? '')) {
    const invocation = gitInvocation(segment);
    if (invocation === null) continue;
    if (invocation.subcommand === 'branch' && isForceDelete(invocation.args)) return forceDeleteReason;
    if (invocation.subcommand === 'push' && isRemoteDelete(invocation.args)) return remoteDeleteReason;
  }
  return null;
}
