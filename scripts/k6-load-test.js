import http from 'k6/http';
import { check, sleep } from 'k6';
import { Rate, Trend } from 'k6/metrics';

const baseUrl = __ENV.API_BASE_URL || 'http://host.docker.internal:5000';
const errorRate = new Rate('app_errors');
const gqlDuration = new Trend('graphql_duration_ms');
const reserveDuration = new Trend('reserve_duration_ms');

const bookIds = [
  'bbbbbbbb-0001-0000-0000-000000000001',
  'bbbbbbbb-0002-0000-0000-000000000002',
  'bbbbbbbb-0004-0000-0000-000000000004',
  'bbbbbbbb-0005-0000-0000-000000000005',
  'bbbbbbbb-0006-0000-0000-000000000006',
];

const userIds = [
  '11111111-1111-1111-1111-111111111111',
  '22222222-2222-2222-2222-222222222222',
  '33333333-3333-3333-3333-333333333333',
  '44444444-4444-4444-4444-444444444444',
  '55555555-5555-5555-5555-555555555555',
];

export const options = {
  scenarios: {
    catalog_and_graphql: {
      executor: 'constant-vus',
      vus: 20,
      duration: '15s',
      exec: 'browseAndGraphql',
    },
    race_condition_burst: {
      executor: 'per-vu-iterations',
      vus: 30,
      iterations: 1,
      startTime: '2s',
      exec: 'raceReservationBurst',
    },
  },
  thresholds: {
    http_req_failed: ['rate<0.01'],
    http_req_duration: ['p(95)<500'],
    graphql_duration_ms: ['p(95)<400'],
    reserve_duration_ms: ['p(95)<500'],
    app_errors: ['rate<0.01'],
  },
};

export function browseAndGraphql() {
  const booksRes = http.get(`${baseUrl}/books`, {
    headers: { 'X-Correlation-Id': `k6-books-${__VU}-${__ITER}` },
  });
  const okBooks = check(booksRes, {
    'GET /books status 200': (r) => r.status === 200,
    'GET /books returns array': (r) => r.body && r.body.startsWith('['),
  });

  const gqlPayload = JSON.stringify({
    query: '{ books(availableOnly: true) { id title availableCopies } summary { totalBooks availableCopies } }',
  });
  const gqlRes = http.post(`${baseUrl}/graphql`, gqlPayload, {
    headers: {
      'Content-Type': 'application/json',
      'X-Correlation-Id': `k6-gql-${__VU}-${__ITER}`,
    },
  });
  gqlDuration.add(gqlRes.timings.duration);
  const okGql = check(gqlRes, {
    'POST /graphql status 200': (r) => r.status === 200,
    'POST /graphql has data': (r) => r.body && r.body.includes('"data"'),
  });

  errorRate.add(!(okBooks && okGql));
  sleep(0.3);
}

export function raceReservationBurst() {
  const bookId = bookIds[__VU % bookIds.length];
  const userId = userIds[__VU % userIds.length];
  const priority = (__VU % 3) + 1;

  const payload = JSON.stringify({ bookId, userId, priority });
  const res = http.post(`${baseUrl}/reservations`, payload, {
    headers: {
      'Content-Type': 'application/json',
      'X-Correlation-Id': `k6-race-${__VU}`,
    },
  });
  reserveDuration.add(res.timings.duration);

  const ok = check(res, {
    'POST /reservations status 202': (r) => r.status === 202,
    'POST /reservations returns Pending': (r) => r.body && r.body.includes('"Pending"'),
  });
  errorRate.add(!ok);
}
