import 'package:flutter/material.dart';
import 'package:go_router/go_router.dart';

import 'screens/admin_screen.dart';
import 'screens/admin_user_screen.dart';
import 'screens/checklist_screen.dart';
import 'screens/expense_form_screen.dart';
import 'screens/profile_screen.dart';
import 'screens/expenses_screen.dart';
import 'screens/itinerary_screen.dart';
import 'screens/join_trip_screen.dart';
import 'screens/login_screen.dart';
import 'screens/place_form_screen.dart';
import 'screens/places_screen.dart';
import 'screens/register_screen.dart';
import 'screens/trip_detail_screen.dart';
import 'screens/trip_form_screen.dart';
import 'screens/trips_screen.dart';
import 'state/auth_provider.dart';

GoRouter createRouter(AuthProvider auth) {
  return GoRouter(
    initialLocation: '/trips',
    // Oturum durumu değişince yönlendirme kuralları yeniden çalışır
    refreshListenable: auth,
    redirect: (context, state) {
      final location = state.matchedLocation;
      final onAuthPage = location == '/login' || location == '/register';

      switch (auth.status) {
        case AuthStatus.unknown:
          return location == '/splash' ? null : '/splash';
        case AuthStatus.unauthenticated:
          return onAuthPage ? null : '/login';
        case AuthStatus.authenticated:
          if (onAuthPage || location == '/splash') return '/trips';
          // Yönetim paneline yalnızca Admin girebilir
          if (location.startsWith('/admin') && !(auth.user?.isAdmin ?? false)) return '/trips';
          return null;
      }
    },
    routes: [
      GoRoute(
        path: '/splash',
        builder: (context, state) => const Scaffold(
          body: Center(child: CircularProgressIndicator()),
        ),
      ),
      GoRoute(
        path: '/login',
        builder: (context, state) => const LoginScreen(),
      ),
      GoRoute(
        path: '/register',
        builder: (context, state) => const RegisterScreen(),
      ),
      GoRoute(
        path: '/profile',
        builder: (context, state) => const ProfileScreen(),
      ),
      // Yönetim paneli (yalnızca Admin)
      GoRoute(
        path: '/admin',
        builder: (context, state) => const AdminScreen(),
        routes: [
          GoRoute(
            path: 'users/:userId',
            builder: (context, state) =>
                AdminUserScreen(userId: state.pathParameters['userId']!),
          ),
        ],
      ),
      GoRoute(
        path: '/trips',
        builder: (context, state) => const TripsScreen(),
        // Sabit yollar (new, join) ':id' yolundan önce tanımlanmalı
        routes: [
          GoRoute(
            path: 'new',
            builder: (context, state) => const TripFormScreen(),
          ),
          GoRoute(
            path: 'join',
            builder: (context, state) => const JoinTripScreen(),
          ),
          GoRoute(
            path: ':id',
            builder: (context, state) {
              final id = int.parse(state.pathParameters['id']!);
              return TripDetailScreen(tripId: id);
            },
            routes: [
              GoRoute(
                path: 'edit',
                builder: (context, state) {
                  final id = int.parse(state.pathParameters['id']!);
                  return TripFormScreen(tripId: id);
                },
              ),
              // Günlük plan
              GoRoute(
                path: 'itinerary',
                builder: (context, state) {
                  final id = int.parse(state.pathParameters['id']!);
                  return ItineraryScreen(tripId: id);
                },
              ),
              // Ortak "Yanımıza Alınacaklar" listesi
              GoRoute(
                path: 'checklist',
                builder: (context, state) {
                  final id = int.parse(state.pathParameters['id']!);
                  return ChecklistScreen(tripId: id);
                },
              ),
              // Ortak harcamalar, borç özeti ve harcama formları
              GoRoute(
                path: 'expenses',
                builder: (context, state) {
                  final id = int.parse(state.pathParameters['id']!);
                  return ExpensesScreen(tripId: id);
                },
                routes: [
                  GoRoute(
                    path: 'new',
                    builder: (context, state) {
                      final id = int.parse(state.pathParameters['id']!);
                      return ExpenseFormScreen(tripId: id);
                    },
                  ),
                  GoRoute(
                    path: ':expenseId/edit',
                    builder: (context, state) {
                      final id = int.parse(state.pathParameters['id']!);
                      final expenseId = int.parse(state.pathParameters['expenseId']!);
                      return ExpenseFormScreen(tripId: id, expenseId: expenseId);
                    },
                  ),
                ],
              ),
              // Fikir havuzu ve mekan formları
              GoRoute(
                path: 'places',
                builder: (context, state) {
                  final id = int.parse(state.pathParameters['id']!);
                  return PlacesScreen(tripId: id);
                },
                routes: [
                  GoRoute(
                    path: 'new',
                    builder: (context, state) {
                      final id = int.parse(state.pathParameters['id']!);
                      return PlaceFormScreen(tripId: id);
                    },
                  ),
                  GoRoute(
                    path: ':placeId/edit',
                    builder: (context, state) {
                      final id = int.parse(state.pathParameters['id']!);
                      final placeId = int.parse(state.pathParameters['placeId']!);
                      return PlaceFormScreen(tripId: id, placeId: placeId);
                    },
                  ),
                ],
              ),
            ],
          ),
        ],
      ),
    ],
  );
}
