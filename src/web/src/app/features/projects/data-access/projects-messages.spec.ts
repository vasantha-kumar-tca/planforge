import { projectCreatedMessage } from './projects-messages';

describe('projects messages', () => {
  it('tells the person to add requirements next after creating a project', () => {
    expect(projectCreatedMessage('Payments revamp')).toBe(
      'Created Payments revamp. Next, add its requirements.',
    );
  });
});
