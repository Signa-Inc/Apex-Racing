# Всё, что в машине крутится, должно крутиться ровно: колесо вокруг своей оси, руль вокруг своей.
# В скачанных моделях колёса часто стоят с развалом, а у руля сзади висят рычаги, поэтому ось ищем по самому ободу.
import math
import numpy as np
from mathutils import Matrix, Vector

def ring(points, axis, rounds=12):
    """Центр и ось обода: берём самые дальние от оси точки по секторам и проводим через них плоскость и окружность."""
    axis = np.array(axis, float) / np.linalg.norm(axis)
    center = points.mean(0)
    radius = 0
    for _ in range(rounds):
        side = np.cross(axis, (0, 0, 1) if abs(axis[2]) < .9 else (1, 0, 0)); side /= np.linalg.norm(side); up = np.cross(axis, side)
        flat = points - center
        x, y, z = flat @ side, flat @ up, flat @ axis
        far = np.hypot(x, y)
        sector = (np.floor((np.arctan2(y, x) + math.pi) / (2 * math.pi) * 48).astype(int)) % 48
        rim, middle = [], []
        for k in range(48):
            here = np.nonzero(sector == k)[0]
            if not len(here): continue
            best = far[here].max()
            band = here[far[here] > best - .006]                 # весь край обода, а не одна точка: иначе ось гуляет на толщину обода
            rim.append((x[here[far[here].argmax()]], y[here[far[here].argmax()]]))
            middle.append(points[band].min(0) / 2 + points[band].max(0) / 2)
        rim, middle = np.array(rim), np.array(middle)
        keep = np.ones(len(rim), bool)
        for _ in range(4):                                       # срезанный низ руля в окружность не берём
            a = np.c_[2 * rim[keep], np.ones(keep.sum())]
            cx, cy, c = np.linalg.lstsq(a, (rim[keep] ** 2).sum(1), rcond=None)[0]
            radius = math.sqrt(c + cx * cx + cy * cy)
            miss = np.abs(np.hypot(rim[:, 0] - cx, rim[:, 1] - cy) - radius)
            keep = miss <= max(.004, np.percentile(miss, 70))
        plane = middle - middle.mean(0)
        normal = np.linalg.svd(plane)[2][2]
        if normal @ axis < 0: normal = -normal
        center = center + side * cx + up * cy
        center = center + normal * ((middle.mean(0) - center) @ normal)
        axis = normal
    return center, axis, radius

def straighten(meshes, tires):
    """Ставит колесо ровно: ось шины становится осью X, центр — началом координат. Возвращает наклон в градусах."""
    total = 0
    for _ in range(4):
        # Шина — тело вращения, поэтому её ось видна по разбросу поверхности: вдоль оси он меньше, а поперёк одинаков.
        spots, areas = [], []
        for m in tires:
            for f in m.polygons: spots.append(f.center[:]); areas.append(f.area)
        spots, areas = np.array(spots), np.array(areas); areas = areas / areas.sum()
        middle = (spots * areas[:, None]).sum(0)
        spread = np.cov((spots - middle).T, aweights=areas)
        axis = Vector(np.linalg.eigh(spread)[1][:, 0])
        if axis.x < 0: axis = -axis
        angle = axis.angle(Vector((1, 0, 0)))
        change = axis.rotation_difference(Vector((1, 0, 0))).to_matrix().to_4x4() @ Matrix.Translation(-Vector((0, middle[1], middle[2])))
        for m in meshes: m.transform(change)
        total += math.degrees(angle)
        if angle < 1e-4: break
    # Центр уточняем по беговой дорожке: рисунок протектора может быть гуще с одной стороны.
    points = np.array([v.co[:] for m in tires for v in m.vertices])
    angle, far = np.arctan2(points[:, 2], points[:, 1]), np.hypot(points[:, 1], points[:, 2])
    sector = (np.floor((angle + math.pi) / (2 * math.pi) * 36).astype(int)) % 36
    edge = np.array([points[np.nonzero(sector == k)[0][far[sector == k].argmax()]] for k in range(36) if (sector == k).any()])
    cy, cz, _ = np.linalg.lstsq(np.c_[2 * edge[:, 1:], np.ones(len(edge))], (edge[:, 1:] ** 2).sum(1), rcond=None)[0]
    for m in meshes: m.transform(Matrix.Translation((0, -cy, -cz)))
    return total
