import 'package:flutter/widgets.dart';

/// Ekran genişliğine göre düzen sınıfları (Material 3 kırılım noktaları).
/// Telefon dikey: compact, telefon yatay / küçük tablet: medium, tablet ve masaüstü: expanded.
enum ScreenSize { compact, medium, expanded }

class Responsive {
  Responsive._();

  static const double mediumBreakpoint = 600;
  static const double expandedBreakpoint = 900;

  static ScreenSize sizeOf(double width) {
    if (width >= expandedBreakpoint) return ScreenSize.expanded;
    if (width >= mediumBreakpoint) return ScreenSize.medium;
    return ScreenSize.compact;
  }

  static ScreenSize of(BuildContext context) => sizeOf(MediaQuery.sizeOf(context).width);

  /// Kart listelerinde sütun sayısı: telefonda 1, küçük tablette 2, geniş ekranda 3
  static int columnsFor(double width) => switch (sizeOf(width)) {
        ScreenSize.compact => 1,
        ScreenSize.medium => 2,
        ScreenSize.expanded => 3,
      };
}
